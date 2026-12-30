using DexManager.Models;
using DexManager.Services;
using DexManager.Utils;

namespace DexManager.ServiceTests;

// The Mac DexOrchestrator is not the Windows file, so its complete hidden start,
// stop and frame-rate rules are exercised here with real child processes.
internal static class DexStartTests
{
    private const string Identity = "serial:DEXPHONE";

    internal static readonly Action[] All =
    {
        HiddenDexStartsOnTheHelperDisplayAndStopsCleanly,
        HiddenDexStopsAfterThePhoneDisconnects,
        HiddenDexNeverResetsAnotherOwnersOverlayOnShutdown,
        HighFrameRateNeedsConfirmationBeforeTouchingThePhone,
        ConfirmedHighFrameRateKeepsThePhoneScreenOn,
        AppWindowNeedsTheSameConfirmation
    };

    private static void HiddenDexStartsOnTheHelperDisplayAndStopsCleanly()
    {
        using var context = new Context(hidden: true, fps: 60);
        context.Profile.VirtualDisplay.KeepBluetoothAudioOnDexStart = true;
        context.Profile.Scrcpy.StayAwake = true;
        context.Profile.Scrcpy.TurnScreenOff = true;
        Require(context.Start(false), "Hidden DeX must start.");
        var scrcpy = context.Lines.Single(line => line.StartsWith("SCRCPY|"));
        Require(scrcpy.Contains("--display-id " + FakeDexPhone.HiddenDisplay), "scrcpy must show the helper's display.");
        Require(scrcpy.Contains("--hwdec=auto") && scrcpy.Contains("--keep-active"), "scrcpy 5 options must be used: " + scrcpy);
        Require(!scrcpy.Contains(" -S"), "Hidden DeX must leave the phone screen on.");
        Require(context.Lines.Any(line => line.EndsWith(" keep-active keep-bluetooth")),
            "The saved keep-awake and Bluetooth choices must reach the helper.");
        Require(context.Services.Dex.RequiresPhoneScreenOn, "A hidden session must block other screen-off requests.");
        Require(context.Stop(), "Stop must confirm cleanup.");
        Require(context.Lines.Contains("HELPER_STOP") && !context.Services.Dex.IsRunning, "Stop must end the helper.");
        context.RequireNoOverlayChange();
    }

    private static void HiddenDexStopsAfterThePhoneDisconnects()
    {
        using var context = new Context(hidden: true, fps: 60);
        Require(context.Start(false), "Hidden DeX must start.");
        File.WriteAllText(Path.Combine(context.Directory, "offline"), "1");
        Require(context.Stop(), "Closing the helper channel must not need the phone.");
        Require(context.Services.Dex.IsCleanupComplete, "Nothing may stay pending for a closed channel.");
    }

    private static void HiddenDexNeverResetsAnotherOwnersOverlayOnShutdown()
    {
        using var context = new Context(hidden: true, fps: 60);
        context.Services.Dex.ShutdownAsync(FakeDexPhone.Serial, Identity).GetAwaiter().GetResult();
        context.RequireNoOverlayChange();
    }

    private static void HighFrameRateNeedsConfirmationBeforeTouchingThePhone()
    {
        using var context = new Context(hidden: true, fps: 144);
        Reject(() => context.Start(false));
        Require(!context.Lines.Any(line => line.StartsWith("SCRCPY|") || line.Contains("push ")),
            "An unconfirmed start must not launch anything.");
        Require(context.Services.Dex.IsCleanupComplete, "A refused start must leave no cleanup.");
    }

    private static void ConfirmedHighFrameRateKeepsThePhoneScreenOn()
    {
        using var context = new Context(hidden: true, fps: 120);
        Require(context.Start(true), "A confirmed 120 FPS start must work.");
        Require(context.Lines.Single(line => line.StartsWith("SCRCPY|")).Contains("--max-fps 120"), "120 FPS must be passed.");
        Require(context.Services.Scrcpy.RequiresPhoneScreenOn, "120 FPS must keep the phone screen on.");
        Require(context.Stop() && !context.Services.Scrcpy.RequiresPhoneScreenOn, "The rule must end with the session.");
        Reject(() => context.Start(false));
    }

    private static void AppWindowNeedsTheSameConfirmation()
    {
        using var context = new Context(hidden: false, fps: 60);
        var slot = context.Profile.SingleWindowSlots[0];
        slot.StartAppPackage = "com.example.app";
        slot.MaxFps = 120;
        slot.TurnScreenOff = true;
        Reject(() => context.Services.SingleWindows.Start(1, slot, FakeDexPhone.Serial));
        Require(!context.Lines.Any(line => line.StartsWith("SCRCPY|")), "An unconfirmed window must not start.");
        context.Services.SingleWindows.Start(1, slot, FakeDexPhone.Serial, true);
        Require(!context.Lines.Single(line => line.StartsWith("SCRCPY|")).Contains(" -S"),
            "120 FPS app windows must keep the phone screen on.");
        context.Services.SingleWindows.Stop(1);
        slot.MaxFps = 60;
        context.Services.SingleWindows.Start(1, slot, FakeDexPhone.Serial);
        Require(context.Lines.Last(line => line.StartsWith("SCRCPY|")).Contains(" -S"),
            "The saved screen-off choice must return below 120 FPS.");
        context.Services.SingleWindows.Stop(1);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("The operation must be refused.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Context : IDisposable
    {
        internal readonly string Directory = Path.Combine(Path.GetTempPath(), "dxm-dex-" + Guid.NewGuid().ToString("N"));
        internal readonly DeviceRuntimeServiceSet Services;
        internal readonly DeviceRunSettingsProfile Profile;
        private readonly ProcessRunner _runner;

        internal Context(bool hidden, int fps)
        {
            System.IO.Directory.CreateDirectory(Directory);
            Environment.SetEnvironmentVariable(FakeDexPhone.Variable, Directory);
            var log = new LogService();
            _runner = new ProcessRunner(log);
            var settings = AppSettings.CreateDefault();
            settings.Features.ManagedFileTransferEnabled = false;
            Profile = settings.GetOrCreateDeviceRunSettings(Identity);
            Profile.VirtualDisplay.HidePhonePreview = hidden;
            Profile.Scrcpy.MaxFps = fps;
            var executable = Environment.ProcessPath;
            Services = new DeviceRuntimeServiceFactory(executable, executable, 5000, _runner,
                new AdbService(executable, 5000, _runner, log), new ScrcpyLaunchCoordinator(),
                new SettingsService(log, Directory), settings, log, new DeviceRuntimeSessionRegistry()).Create();
        }

        internal string[] Lines
        {
            get
            {
                var path = Path.Combine(Directory, "log");
                return File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
            }
        }

        internal bool Start(bool confirmed) => Services.Dex.StartAsync(FakeDexPhone.Serial, Identity,
            CancellationToken.None, confirmed).GetAwaiter().GetResult();

        internal bool Stop() => Services.Dex.StopOrConfirmCleanupAsync().GetAwaiter().GetResult();

        internal void RequireNoOverlayChange() => Require(!Lines.Any(line =>
            line.Contains("settings put global overlay_display_devices") ||
            line.Contains("settings delete global overlay_display_devices")),
            "Hidden DeX must not change overlay_display_devices.");

        public void Dispose()
        {
            Services.Scrcpy.Dispose();
            Services.SingleWindows.Dispose();
            _runner.BeginShutdown();
            Environment.SetEnvironmentVariable(FakeDexPhone.Variable, null);
            System.IO.Directory.Delete(Directory, true);
        }
    }
}
