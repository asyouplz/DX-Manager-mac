using DexManager.Mac.Hosting;
using DexManager.Models;
using DexManager.Services;

namespace DexManager.Tests;

// Per-phone run settings, recent choices and packaged file lookups.
public sealed class RunSettingsAndPackagingTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "DXM.ParityTest." + Guid.NewGuid().ToString("N"));

    [Fact]
    public void BluetoothChoiceIsPerPhoneAndSurvivesTurningHiddenPreviewOff()
    {
        var service = new SettingsService(new LogService(), directory);
        var settings = AppSettings.CreateDefault();
        settings.GetOrCreateDeviceRunSettings("phone-b");
        var store = new MacRunSettingsStore(service, settings);
        var run = GuiRunSettings.Read(store.GetSnapshot("phone-a"), 0);
        Assert.False(run.KeepBluetoothAudioOnDexStart);
        run.HidePhonePreview = run.KeepBluetoothAudioOnDexStart = true;
        store.UpdateAndSave("phone-a", p => run.Apply(p, 0));
        run.HidePhonePreview = false;
        store.UpdateAndSave("phone-a", p => run.Apply(p, 0));

        var loaded = service.Load();
        Assert.True(loaded.GetOrCreateDeviceRunSettings("phone-a").VirtualDisplay.KeepBluetoothAudioOnDexStart);
        Assert.False(loaded.GetOrCreateDeviceRunSettings("phone-b").VirtualDisplay.KeepBluetoothAudioOnDexStart);
        Assert.EndsWith(" keep-active keep-bluetooth", LoopbackDexProtocol.BuildShellCommand(new string('a', 32), true, true));
    }

    [Fact]
    public void RecentAppsStayWithTheirPhoneNewestFirstAndKeepKnownNames()
    {
        var service = new SettingsService(new LogService(), directory);
        var settings = AppSettings.CreateDefault();
        var store = new MacRunSettingsStore(service, settings);
        store.UpdateAndSave("phone-a", p =>
        {
            GuiRunSettings.RememberApp(p, "com.example.mail", "Mail");
            GuiRunSettings.RememberApp(p, "com.example.maps", "Maps");
            GuiRunSettings.RememberApp(p, "com.example.mail", "com.example.mail");
            GuiRunSettings.RememberApp(p, "", "none");
        });
        var apps = service.Load().GetOrCreateDeviceRunSettings("phone-a").RememberedApps;
        Assert.Equal(new[] { "Mail", "Maps" }, apps.Select(app => app.Name));
        Assert.Empty(service.Load().GetOrCreateDeviceRunSettings("phone-b").RememberedApps);
        var profile = settings.GetOrCreateDeviceRunSettings("phone-c");
        for (var i = 0; i < 30; i++) GuiRunSettings.RememberApp(profile, "com.example.app" + i, "App " + i);
        Assert.Equal(GuiRunSettings.MaximumRememberedApps, profile.RememberedApps.Count);
        Assert.Equal("App 29", profile.RememberedApps[0].Name);
    }

    [Fact]
    public void RecentResolutionsSkipPresetsAndSurviveSaving()
    {
        var service = new SettingsService(new LogService(), directory);
        var settings = AppSettings.CreateDefault();
        Assert.False(settings.RememberCustomResolution(2560, 1440));
        for (var i = 0; i < 7; i++)
        {
            var width = 1700 + i;
            service.UpdateAndSave(settings, s => s.RememberCustomResolution(width, 1000));
        }
        service.UpdateAndSave(settings, s => s.RememberCustomResolution(1703, 1000));
        var saved = service.Load().RecentCustomResolutions;
        Assert.Equal(new[] { 1703, 1706, 1705, 1704, 1702 }, saved.Select(size => size.Width));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(60, false)]
    [InlineData(119, false)]
    [InlineData(120, true)]
    [InlineData(240, true)]
    public void FrameRatesFrom120NeedConfirmation(int fps, bool required)
    {
        FrameRateRules.RequireConsent(fps, true);
        if (required) Assert.Throws<InvalidOperationException>(() => FrameRateRules.RequireConsent(fps, false));
        else FrameRateRules.RequireConsent(fps, false);
    }

    [Fact]
    public void CustomFrameRateInAnAppProfileIsNotResetWhenLoading()
    {
        var service = new SettingsService(new LogService(), directory);
        var settings = AppSettings.CreateDefault();
        service.UpdateAndSave(settings, s => s.GetOrCreateDeviceRunSettings("phone-a").SingleWindowAppProfiles.Add(
            new SingleWindowAppProfile { PackageName = "com.example.app", Width = 1600, Height = 900, Dpi = 150, BitRate = "8M", MaxFps = 90 }));
        Assert.Equal(90, service.Load().GetOrCreateDeviceRunSettings("phone-a").SingleWindowAppProfiles.Single().MaxFps);
    }

    [Fact]
    public void SharedStorageRootIsAnAllowedPhoneFolder()
    {
        var service = new SettingsService(new LogService(), directory);
        var settings = AppSettings.CreateDefault();
        service.UpdateAndSave(settings, s => s.Paths.FileTransferTargetFolder = "/sdcard/");
        Assert.Equal("/sdcard/", service.Load().Paths.FileTransferTargetFolder);
    }

    [Fact]
    public void BundledCompanionIsFoundBesideTheToolOrInAppResources()
    {
        var macOs = Path.Combine(directory, "DX Manager.app", "Contents", "MacOS");
        var apk = Path.Combine(directory, "DX Manager.app", "Contents", "Resources", "tools", "companion", "DX-Companion.apk");
        Directory.CreateDirectory(macOs); Directory.CreateDirectory(Path.GetDirectoryName(apk));
        File.WriteAllText(apk, "x");
        Assert.Equal(apk, DisplayCleanupPermissionService.FindBundledApk(macOs));
        Assert.Equal(Path.Combine(directory, "tools", "companion", "DX-Companion.apk"),
            DisplayCleanupPermissionService.FindBundledApk(directory));
    }

    [Fact]
    public void RepositoryCompanionIsTheOfficialSignedApk()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "DexManager.Mac.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var apk = Path.Combine(root.FullName, "companion", "release", "DX-Companion.apk");
        Assert.Equal(DXCompanionShared.CompanionRelease.ApkSha256,
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(apk))));
        Assert.Equal(DXCompanionShared.CompanionRelease.CertificateSha256,
            DexManager.Utils.ApkSigningCertificateReader.ReadSingleV2CertificateSha256(apk), ignoreCase: true);
    }

    [Theory]
    [InlineData("192.168.0.5:37123", true)]
    [InlineData("adb-R3CX-abc._adb-tls-connect._tcp", true)]
    [InlineData("R3CX", false)]
    public void WirelessTransportsIncludeDiscoveredNames(string serial, bool wireless) =>
        Assert.Equal(wireless, AdbService.IsWirelessSerial(serial));

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
