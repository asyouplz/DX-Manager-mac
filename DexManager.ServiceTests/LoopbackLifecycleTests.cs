using System.Diagnostics;
using DexManager.Models;
using DexManager.Services;
using DexManager.Utils;

namespace DexManager.ServiceTests;

internal static class LoopbackLifecycleTests
{
    internal static readonly Action[] All =
    {
        BundledHelperMatchesPinnedHash,
        MissingOrModifiedHelperIsRejected,
        ReadySessionStopsOnlyItsOwnHelper,
        KeepPhoneActiveReachesTheLaunchedHelper,
        DefaultSessionDoesNotRequestKeepPhoneActive,
        KeepPhoneActiveWarningDoesNotFailStartupOrStop,
        BluetoothSettingReachesTheLaunchedHelper,
        DefaultSessionDoesNotRequestBluetooth,
        BluetoothReportsAreLoggedWithoutPayloads,
        TwoDeviceSessionsStayIndependent,
        CancellationStopsPendingHelper,
        HelperFailureDoesNotFallBackToOverlay,
        TransferFailureDoesNotStartHelper,
        ExistingOverlayPreventsHiddenModeWithoutMutation,
        ShutdownGatePreventsNewDeviceProcesses,
        UnresponsiveHelperHasBoundedOwnedCleanup,
        DisconnectedDeviceSkipsRemoteFileCleanup,
        ShutdownStopsExistingChannelWithoutNewAdbProcess,
        CleanupUnconfirmedIsRecordedSeparatelyFromChannelExit,
        LateHelperOutputIsReadBeforeTheChannelCloses,
        WrongDeviceIdentityPreventsHelperTransfer,
        DeviceReplacementAfterPushPreventsHelperExecution
    };

    private static void BundledHelperMatchesPinnedHash()
    {
        LoopbackDexService.VerifyHelper(Path.Combine(AppContext.BaseDirectory, "tools", "loopback", "dxm-loopback.jar"));
    }

    private static void MissingOrModifiedHelperIsRejected()
    {
        using var context = new TestContext();
        var path = Path.Combine(context.Directory, "invalid.jar");
        Reject<InvalidOperationException>(() => LoopbackDexService.VerifyHelper(path));
        File.WriteAllText(path, "not the bundled helper");
        Reject<InvalidOperationException>(() => LoopbackDexService.VerifyHelper(path));
        Require(context.Lines.Length == 0, "Integrity validation must not invoke ADB.");
    }

    private static void ReadySessionStopsOnlyItsOwnHelper()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        var lease = display.EnsureVirtualDisplay("dxm-test-first", HiddenSettings(), 1000, () => false, "serial:dxm-test-first");
        try
        {
            Require(lease.IsLoopback && lease.DisplayId == 41 && lease.Serial == "dxm-test-first",
                "The actual service must bind the announced display to the requested device.");
            Require(!lease.OwnsOverlaySetting, "Loopback must not claim ownership of a phone overlay.");
            Require(context.IsRunning("dxm-test-first"), "The helper channel must stay alive while DeX is active.");
        }
        finally { display.Release(lease); }
        Require(!context.IsRunning("dxm-test-first"), "Stop must wait for the owned child process to exit.");
        Require(context.Lines.Any(line => line == "STOP|dxm-test-first|" + lease.LoopbackSessionId),
            "Stop must send the session-bound STOP command.");
        Require(!context.Lines.Any(line => line.Contains("shell rm -f ", StringComparison.Ordinal)),
            "The helper removes its own file; cleanup must not open a shell on a possibly reused endpoint.");
        context.RequireNoOverlayMutation();
        Require(display.Release(lease), "Duplicate stop must be safe.");
    }

    private static void KeepPhoneActiveReachesTheLaunchedHelper()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        var lease = display.EnsureVirtualDisplay("dxm-test-first", HiddenSettings(), 1000,
            () => false, "serial:dxm-test-first", keepPhoneActive: true);
        try
        {
            Require(context.Lines.Contains("KEEP_ACTIVE|dxm-test-first|true"),
                "The helper must receive the keep-active choice through the virtual display service.");
            Require(context.Lines.Contains("COMMAND|dxm-test-first|shell -T " +
                    LoopbackDexProtocol.BuildShellCommand(lease.LoopbackSessionId) + " keep-active"),
                "The launched helper command must place keep-active after its session token.");
        }
        finally { display.Release(lease); }
        Require(!context.IsRunning("dxm-test-first") &&
                context.Lines.Contains("STOP|dxm-test-first|" + lease.LoopbackSessionId),
            "An enabled keep-active session must still stop with the original session token.");
        context.RequireNoOverlayMutation();
    }

    private static void DefaultSessionDoesNotRequestKeepPhoneActive()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var lease = service.Start("dxm-test-first", 1000, () => false, "serial:dxm-test-first");
        try
        {
            Require(context.Lines.Contains("KEEP_ACTIVE|dxm-test-first|false"),
                "An omitted keep-active choice must stay disabled.");
            Require(context.Lines.Contains("COMMAND|dxm-test-first|shell -T " +
                    LoopbackDexProtocol.BuildShellCommand(lease.LoopbackSessionId)),
                "A default session must launch the unchanged helper command without an extra argument.");
        }
        finally { service.Release(lease); }
        Require(!context.IsRunning("dxm-test-first"), "The default session must still stop cleanly.");
    }

    private static void KeepPhoneActiveWarningDoesNotFailStartupOrStop()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        const string serial = "dxm-test-keep-active-warning";
        var lease = service.Start(serial, 1000, () => false, "serial:" + serial, keepPhoneActive: true);
        try
        {
            Require(lease.IsLoopback && lease.DisplayId == 41 && context.IsRunning(serial),
                "A keep-active warning before READY must leave a usable running session.");
            var warnings = context.Log.GetSessionEntries().Where(entry =>
                entry.Contains("[WARN]", StringComparison.Ordinal) &&
                entry.Contains("keep_active_unavailable", StringComparison.Ordinal)).ToArray();
            Require(warnings.Length == 1, "The helper warning must be logged once at warning level.");
            Require(!warnings[0].Contains(lease.LoopbackSessionId, StringComparison.Ordinal) &&
                    !warnings[0].Contains(serial, StringComparison.Ordinal),
                "The warning must not expose the helper token or device serial.");
        }
        finally { Require(service.Release(lease), "The warned session must release successfully."); }
        Require(!context.IsRunning(serial) && context.Lines.Contains("STOP|" + serial + "|" + lease.LoopbackSessionId),
            "A warned helper must receive its own STOP command and exit cleanly.");
        Require(!context.Log.GetSessionEntries().Any(entry =>
                entry.Contains("Loopback helper diagnostic:", StringComparison.Ordinal)),
            "A warning must not be stored as a session error and replayed during cleanup.");
        Require(context.Log.GetSessionEntries().Count(entry =>
                entry.Contains("keep_active_unavailable", StringComparison.Ordinal)) == 1,
            "Cleanup must not log the helper warning a second time.");
        context.RequireNoOverlayMutation();
    }

    private static void BluetoothSettingReachesTheLaunchedHelper()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        var settings = HiddenSettings();
        settings.KeepBluetoothAudioOnDexStart = true;
        var lease = display.EnsureVirtualDisplay("dxm-test-first", settings, 1000,
            () => false, "serial:dxm-test-first", keepPhoneActive: true);
        try
        {
            Require(context.Lines.Contains("KEEP_BLUETOOTH|dxm-test-first|true") &&
                    context.Lines.Contains("KEEP_ACTIVE|dxm-test-first|true"),
                "The per-phone Bluetooth choice must reach the helper together with keep-active.");
            Require(context.Lines.Contains("COMMAND|dxm-test-first|shell -T " +
                    LoopbackDexProtocol.BuildShellCommand(lease.LoopbackSessionId) + " keep-active keep-bluetooth"),
                "The launched helper command must place keep-bluetooth after keep-active.");
        }
        finally { display.Release(lease); }
        Require(!context.IsRunning("dxm-test-first"), "A Bluetooth-enabled session must still stop cleanly.");
        context.RequireNoOverlayMutation();
    }

    private static void DefaultSessionDoesNotRequestBluetooth()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        var lease = display.EnsureVirtualDisplay("dxm-test-first", HiddenSettings(), 1000,
            () => false, "serial:dxm-test-first");
        try
        {
            Require(context.Lines.Contains("KEEP_BLUETOOTH|dxm-test-first|false"),
                "The default per-phone setting must leave Bluetooth restoration off.");
            Require(context.Lines.Contains("COMMAND|dxm-test-first|shell -T " +
                    LoopbackDexProtocol.BuildShellCommand(lease.LoopbackSessionId)),
                "A default session must launch the unchanged helper command.");
        }
        finally { display.Release(lease); }
    }

    private static void BluetoothReportsAreLoggedWithoutPayloads()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        const string serial = "dxm-test-bluetooth-reports";
        var lease = service.Start(serial, 1000, () => false, "serial:" + serial, keepBluetoothAudio: true);
        try
        {
            Require(lease.IsLoopback && lease.DisplayId == 41 && context.IsRunning(serial),
                "Bluetooth reports before READY must leave a usable running session.");
            Require(SpinWait.SpinUntil(() => context.Log.GetSessionEntries().Any(entry =>
                    entry.Contains("Loopback helper: bluetooth_restore_requested", StringComparison.Ordinal)), 2000),
                "A known Bluetooth reason must be logged.");
            var entries = context.Log.GetSessionEntries();
            Require(entries.Count(entry => entry.Contains("[WARN]", StringComparison.Ordinal) &&
                    entry.Contains("bluetooth_unavailable", StringComparison.Ordinal)) == 1,
                "The Bluetooth warning must be logged once at warning level.");
            Require(!entries.Any(entry => entry.Contains("02:00:00:00:00:00", StringComparison.Ordinal) ||
                    entry.Contains("unexpected payload", StringComparison.Ordinal)),
                "Unknown helper payloads and addresses must never be logged.");
            Require(!entries.Any(entry => entry.Contains("Loopback helper", StringComparison.Ordinal) &&
                    (entry.Contains(lease.LoopbackSessionId, StringComparison.Ordinal) ||
                     entry.Contains(serial, StringComparison.Ordinal))),
                "Helper report lines must not expose the session token or device serial.");
            Require(!entries.Any(entry => entry.Contains("Loopback helper diagnostic:", StringComparison.Ordinal)),
                "Bluetooth reports must not be stored as a session error.");
        }
        finally { Require(service.Release(lease), "The session must release successfully."); }
        context.RequireNoOverlayMutation();
    }

    private static void TwoDeviceSessionsStayIndependent()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var first = service.Start("dxm-test-first", 1000, () => false, "serial:dxm-test-first");
        VirtualDisplayLease second = null;
        try
        {
            second = service.Start("dxm-test-second", 1000, () => false, "serial:dxm-test-second");
            Require(first.LoopbackSessionId != second.LoopbackSessionId && second.DisplayId == 42,
                "Concurrent sessions must have unique ownership and IDs.");
            var stale = new VirtualDisplayLease { IsLoopback = true, Serial = "dxm-test-second", LoopbackSessionId = first.LoopbackSessionId };
            Require(!service.Release(stale), "A lease with the wrong serial must not release another device.");
            Require(context.IsRunning("dxm-test-first") && context.IsRunning("dxm-test-second"),
                "An invalid lease must leave both sessions alive.");
            Require(service.Release(first), "First session should stop normally.");
            Require(!context.IsRunning("dxm-test-first") && context.IsRunning("dxm-test-second"),
                "Stopping one device must preserve the other helper.");
        }
        finally
        {
            service.Release(first);
            if (second != null) service.Release(second);
        }
        context.RequireNoOverlayMutation();
    }

    private static void CancellationStopsPendingHelper()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var started = Stopwatch.StartNew();
        Reject<OperationCanceledException>(() => service.Start("dxm-test-no-ready", 1000,
            () => started.ElapsedMilliseconds > 1200, "serial:dxm-test-no-ready"));
        Require(context.Lines.Any(line => line.StartsWith("START|dxm-test-no-ready|", StringComparison.Ordinal)),
            "This test must cancel after the helper was started.");
        Require(!context.IsRunning("dxm-test-no-ready"), "Startup cancellation must stop the owned helper.");
        context.RequireNoOverlayMutation();
    }

    private static void HelperFailureDoesNotFallBackToOverlay()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        Reject<InvalidOperationException>(() => display.EnsureVirtualDisplay("dxm-test-early-exit", HiddenSettings(), 1000, () => false, "serial:dxm-test-early-exit"));
        Require(!context.IsRunning("dxm-test-early-exit"), "Failed startup must leave no live child process.");
        context.RequireNoOverlayMutation();
    }

    private static void TransferFailureDoesNotStartHelper()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        Reject<InvalidOperationException>(() => service.Start("dxm-test-push-failure", 1000, () => false, "serial:dxm-test-push-failure"));
        Require(!context.Lines.Any(line => line.StartsWith("START|", StringComparison.Ordinal)),
            "A failed transfer must not execute the helper.");
        context.RequireNoOverlayMutation();
    }

    private static void ExistingOverlayPreventsHiddenModeWithoutMutation()
    {
        using var context = new TestContext();
        var display = new VirtualDisplayService(context.Adb, context.Log);
        Reject<InvalidOperationException>(() => display.EnsureVirtualDisplay("dxm-test-overlay", HiddenSettings(), 1000, () => false, "serial:dxm-test-overlay"));
        Require(!context.Lines.Any(line => line.StartsWith("START|", StringComparison.Ordinal) || line.Contains("|push ", StringComparison.Ordinal)),
            "An existing overlay must be preserved and block hidden startup before helper transfer.");
        context.RequireNoOverlayMutation();
    }

    private static void ShutdownGatePreventsNewDeviceProcesses()
    {
        using var context = new TestContext();
        context.Runner.BlockNewProcessesForWindowsShutdown();
        Reject<OperationCanceledException>(() => new LoopbackDexService(context.Adb, context.Log)
            .Start("dxm-test-first", 1000, () => false, "serial:dxm-test-first"));
        Require(context.Lines.Length == 0, "Windows shutdown must not launch new ADB clients.");
    }

    private static void UnresponsiveHelperHasBoundedOwnedCleanup()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var lease = service.Start("dxm-test-stubborn", 1000, () => false, "serial:dxm-test-stubborn");
        var timer = Stopwatch.StartNew();
        Require(service.Release(lease), "An unresponsive owned child should be terminated.");
        Require(timer.ElapsedMilliseconds < 7000 && !context.IsRunning("dxm-test-stubborn"),
            "Cleanup must be bounded and confirm the owned child is no longer running.");
        context.RequireNoOverlayMutation();
    }

    private static void DisconnectedDeviceSkipsRemoteFileCleanup()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var lease = service.Start("dxm-test-disconnected", 1000, () => false, "serial:dxm-test-disconnected");
        Require(service.Release(lease), "A disconnected device must not block local cleanup.");
        Require(!context.IsRunning("dxm-test-disconnected"), "Disconnect cleanup must stop the owned channel.");
        Require(!context.Lines.Any(line => line.Contains("shell rm -f ", StringComparison.Ordinal)),
            "Disconnected transport must not receive a cleanup shell command.");
        context.RequireNoOverlayMutation();
    }

    private static void ShutdownStopsExistingChannelWithoutNewAdbProcess()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var lease = service.Start("dxm-test-first", 1000, () => false, "serial:dxm-test-first");
        var commandsBeforeShutdown = context.Lines.Count(line => line.StartsWith("COMMAND|", StringComparison.Ordinal));
        context.Runner.BlockNewProcessesForWindowsShutdown();
        Require(service.Release(lease), "Shutdown should release the existing helper channel.");
        Require(!context.IsRunning("dxm-test-first"), "The helper must stop over the existing channel.");
        Require(context.Lines.Count(line => line.StartsWith("COMMAND|", StringComparison.Ordinal)) == commandsBeforeShutdown,
            "Shutdown cleanup must not start an ADB subprocess.");
    }

    private static void WrongDeviceIdentityPreventsHelperTransfer()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        Reject<InvalidOperationException>(() => service.Start("dxm-test-first", 1000,
            () => false, "serial:another-phone"));
        Reject<InvalidOperationException>(() => service.Start("dxm-test-first", 1000,
            () => false, "transport:dxm-test-first"));
        Require(!context.Lines.Any(line => line.Contains("|push ", StringComparison.Ordinal) ||
                line.StartsWith("START|", StringComparison.Ordinal)),
            "A mismatched or temporary identity must prevent transfer and activation.");
    }

    private static void DeviceReplacementAfterPushPreventsHelperExecution()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        Reject<InvalidOperationException>(() => service.Start("dxm-test-replaced", 1000,
            () => false, "serial:dxm-test-replaced"));
        Require(context.Lines.Any(line => line.Contains("|push ", StringComparison.Ordinal)),
            "The fake endpoint must change identity after a real push invocation.");
        Require(!context.Lines.Any(line => line.StartsWith("START|", StringComparison.Ordinal) ||
                line.Contains("shell rm -f ", StringComparison.Ordinal)),
            "Endpoint reuse must not execute or clean files on the replacement phone.");
        context.RequireNoOverlayMutation();
    }

    private static VirtualDisplaySettings HiddenSettings()
    {
        var settings = AppSettings.CreateDefault().VirtualDisplay;
        settings.HidePhonePreview = true;
        return settings;
    }

    private static void CleanupUnconfirmedIsRecordedSeparatelyFromChannelExit()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        var lease = service.Start("dxm-test-unconfirmed", 1000, () => false, "serial:dxm-test-unconfirmed");
        Require(service.Release(lease), "An exited local channel must not block shutdown.");
        Require(SpinWait.SpinUntil(() => context.Log.GetSessionEntries().Any(
                entry => entry.Contains("cleanup was not confirmed on the phone", StringComparison.Ordinal)), 2000),
            "Local process exit must not hide unconfirmed cleanup on the phone.");
        context.RequireNoOverlayMutation();
    }

    private static void LateHelperOutputIsReadBeforeTheChannelCloses()
    {
        using var context = new TestContext();
        var service = new LoopbackDexService(context.Adb, context.Log);
        const string serial = "dxm-test-late-report";
        var lease = service.Start(serial, 1000, () => false, "serial:" + serial);
        // Hold the output reader at the first of the helper's two last lines,
        // so the helper has already exited before the second one is handled.
        context.Log.EntryWritten += (_, _) =>
        {
            if (context.Log.GetSessionEntries().Last().Contains("keep_active_unavailable", StringComparison.Ordinal))
                Thread.Sleep(500);
        };
        Require(service.Release(lease), "Late output must not block shutdown.");
        Require(context.Lines.Contains("STOP|" + serial + "|" + lease.LoopbackSessionId),
            "The helper must have exited through its own STOP command.");
        Require(context.Log.GetSessionEntries().Count(entry =>
                entry.Contains("cleanup was not confirmed on the phone", StringComparison.Ordinal)) == 1,
            "The helper's last message must be handled before its channel is closed.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private sealed class TestContext : IDisposable
    {
        private readonly string _previousLog;
        private readonly string _logPath;
        internal readonly string Directory;
        internal readonly LogService Log = new LogService();
        internal readonly ProcessRunner Runner;
        internal readonly AdbService Adb;

        internal TestContext()
        {
            Directory = Path.Combine(Path.GetTempPath(), "dxm-loopback-tests-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(Directory);
            _logPath = Path.Combine(Directory, "fake-adb.log");
            _previousLog = Environment.GetEnvironmentVariable(FakeAdb.LogVariable);
            Environment.SetEnvironmentVariable(FakeAdb.LogVariable, _logPath);
            Runner = new ProcessRunner(Log);
            Adb = new AdbService(Environment.ProcessPath, 5000, Runner, Log);
        }

        internal string[] Lines => File.Exists(_logPath) ? File.ReadAllLines(_logPath) : Array.Empty<string>();

        internal bool IsRunning(string serial)
        {
            var start = Lines.LastOrDefault(line => line.StartsWith("START|" + serial + "|", StringComparison.Ordinal));
            if (start == null) return false;
            try
            {
                using var process = Process.GetProcessById(int.Parse(start.Split('|')[2]));
                return !process.HasExited;
            }
            catch (ArgumentException) { return false; }
        }

        internal void RequireNoOverlayMutation()
        {
            Require(!Lines.Any(line => line.Contains("settings put global overlay_display_devices", StringComparison.Ordinal) ||
                line.Contains("settings delete global overlay_display_devices", StringComparison.Ordinal)),
                "Hidden mode must never create, overwrite or delete a phone overlay.");
        }

        public void Dispose()
        {
            // This terminates only child processes registered by this runner,
            // never every process with a shared executable name.
            Runner.BeginShutdown();
            Environment.SetEnvironmentVariable(FakeAdb.LogVariable, _previousLog);
            System.IO.Directory.Delete(Directory, true);
        }
    }
}
