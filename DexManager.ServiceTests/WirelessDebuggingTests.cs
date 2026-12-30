using DexManager.Models;
using DexManager.Services;
using DexManager.Utils;

namespace DexManager.ServiceTests;

internal static class WirelessDebuggingTests
{
    private const string Identity = "serial:PHONEA";
    private static readonly string Tls = FakeWirelessPhone.Host + ":" + FakeWirelessPhone.TlsPort;
    private static readonly string Restarted = FakeWirelessPhone.Host + ":" + FakeWirelessPhone.RestartedTlsPort;
    private static readonly string TcpIp = FakeWirelessPhone.Host + ":5555";

    internal static readonly Action[] All =
    {
        PreparationUsesWirelessDebugging,
        HiddenPortIsReadFromTheAdbService,
        RestartedWirelessIsFoundOnItsNewPort,
        ManualConnectFindsTheNewPort,
        AnotherPhoneIsNotTakenAsTheLostOne,
        MdnsAnswerFromGalaxyIsParsed,
        DamagedMdnsAnswersAreIgnored,
        NewNetworkWaitsForApprovalOnThePhone,
        DeclinedNetworkFallsBackWithUsbDebuggingWarning,
        UnsavedKeyFallsBackAndRestoresWirelessDebugging,
        FallbackKeepsWirelessDebuggingTheUserHadEnabled,
        OlderAndroidUsesTcpIpWithoutTouchingWirelessDebugging
    };

    private static void PreparationUsesWirelessDebugging()
    {
        using var context = new Context(34);
        var result = context.Prepare();
        Require(result.Success && result.Endpoint == Tls, "Preparation must connect through Wireless debugging: " + result.Message);
        Require(!context.Phone.Has("tcpip"), "Port 5555 must not be opened when Wireless debugging works.");
        var profile = context.Settings.FindDeviceWirelessConnection(Identity);
        Require(profile.Mode == AdbConnectionMode.Wireless && profile.WirelessPort == FakeWirelessPhone.TlsPort,
            "The Wireless debugging endpoint must be saved for the phone.");
        Require(!result.Message.StartsWith("Wireless.", StringComparison.Ordinal), "The status text is missing.");
        Require(result.Message == LocalizationService.Get("Wireless.ConnectedWirelessDebugging"),
            "The result must say what to do if turning off USB debugging stops wireless.");
    }

    private static void HiddenPortIsReadFromTheAdbService()
    {
        using var context = new Context(37);
        context.Phone.Set("port-hidden", "1");
        var result = context.Prepare();
        Require(result.Success && result.Endpoint == Tls && !context.Phone.Has("tcpip"),
            "A hidden port property must not cause the 5555 fallback: " + result.Message);
    }

    private static void RestartedWirelessIsFoundOnItsNewPort()
    {
        using var context = new Context(37);
        context.Phone.Set("port-hidden", "1");
        Require(context.Prepare().Success, "Preparation failed.");
        context.Phone.TurnOffUsbDebugging();
        Require(!context.Wireless.TryReconnect(false) && context.Adb.GetDevices(false).Count == 0,
            "The fixture must reproduce the stopped adbd.");
        context.Phone.SwitchWirelessDebuggingOffAndOn();
        context.SkipReconnectCooldown();
        Require(context.Wireless.TryReconnect(false), "Reconnect must find the new port without USB debugging.");
        var profile = context.Settings.FindDeviceWirelessConnection(Identity);
        Require(profile.WirelessPort == FakeWirelessPhone.RestartedTlsPort, "The new port must be saved.");
        Require(context.Adb.GetDevices(false).Single().Serial == Restarted, "Only the new connection must remain.");
    }

    private static void ManualConnectFindsTheNewPort()
    {
        using var context = new Context(37);
        Require(context.Prepare().Success, "Preparation failed.");
        context.Phone.TurnOffUsbDebugging();
        context.Phone.SwitchWirelessDebuggingOffAndOn();
        var result = context.Wireless.ConnectForDevice(Identity, FakeWirelessPhone.Host, FakeWirelessPhone.TlsPort, true);
        Require(result.Success && result.Endpoint == Restarted, "Connect must replace the old port: " + result.Message);
    }

    private static void AnotherPhoneIsNotTakenAsTheLostOne()
    {
        using var context = new Context(37);
        Require(context.Prepare().Success, "Preparation failed.");
        context.Phone.TurnOffUsbDebugging();
        context.Phone.SwitchWirelessDebuggingOffAndOn();
        context.Wireless.DirectMdnsQuery = (hosts, timeout) => new[]
        {
            new AdbMdnsServiceRecord("adb-PHONEB-abcdef", "_adb-tls-connect._tcp", FakeWirelessPhone.Host, FakeWirelessPhone.RestartedTlsPort)
        };
        Require(!context.Wireless.TryReconnect(false), "Another phone's service must not be used.");
    }

    private static void MdnsAnswerFromGalaxyIsParsed()
    {
        // Same layout as the phone's answer: PTR, SRV and A with name compression.
        var packet = MdnsAnswer(120, 34353);
        var record = WirelessMdnsQuery.Parse(packet, packet.Length, "192.0.2.45").Single();
        Require(record.InstanceName == "adb-PHONEA-yIgULk" && record.Port == 34353 &&
            record.Host == "192.0.2.45" && record.ServiceType == "_adb-tls-connect._tcp", "The answer was read incorrectly.");
        var removed = MdnsAnswer(0, 34353);
        Require(WirelessMdnsQuery.Parse(removed, removed.Length, "192.0.2.45").Count == 0, "A removed service must be ignored.");
        var query = WirelessMdnsQuery.BuildQuery();
        Require(WirelessMdnsQuery.Parse(query, query.Length, "192.0.2.45").Count == 0, "A query is not an answer.");
    }

    private static void DamagedMdnsAnswersAreIgnored()
    {
        var packet = MdnsAnswer(120, 34353);
        for (var length = 0; length < packet.Length; length++) WirelessMdnsQuery.Parse(packet, length, "192.0.2.45");
        var random = new Random(7);
        for (var round = 0; round < 20000; round++)
        {
            var damaged = (byte[])packet.Clone();
            for (var change = 0; change < 4; change++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
            WirelessMdnsQuery.Parse(damaged, damaged.Length, "192.0.2.45");
        }
        // A name that points at itself must end.
        var loop = new byte[] { 0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0xc0, 12, 0, 33, 0, 1, 0, 0, 0, 1, 0, 0 };
        Require(WirelessMdnsQuery.Parse(loop, loop.Length, "192.0.2.45").Count == 0, "A name loop must be rejected.");
    }

    private static byte[] MdnsAnswer(int lifetime, int port)
    {
        var bytes = new List<byte> { 0, 0, 0x84, 0, 0, 0, 0, 1, 0, 0, 0, 2 };
        void Label(string text) { bytes.Add((byte)text.Length); bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(text)); }
        void Head(int type, int size) => bytes.AddRange(new byte[] { 0, (byte)type, 0, 1, 0, 0, 0, (byte)lifetime, 0, (byte)size });
        Label("_adb-tls-connect"); Label("_tcp"); Label("local"); bytes.Add(0);
        Head(12, 20); var instance = bytes.Count; Label("adb-PHONEA-yIgULk"); bytes.AddRange(new byte[] { 0xc0, 12 });
        bytes.AddRange(new byte[] { 0xc0, (byte)instance }); Head(33, 11);
        bytes.AddRange(new byte[] { 0, 0, 0, 0, (byte)(port >> 8), (byte)port }); var host = bytes.Count; Label("ph"); bytes.AddRange(new byte[] { 0xc0, 34 });
        bytes.AddRange(new byte[] { 0xc0, (byte)host }); Head(1, 4); bytes.AddRange(new byte[] { 192, 0, 2, 45 });
        return bytes.ToArray();
    }

    private static void NewNetworkWaitsForApprovalOnThePhone()
    {
        using var context = new Context(34);
        context.Phone.Set("untrusted-network", "1");
        var result = context.Prepare();
        Require(result.Success && result.Endpoint == Tls, "Approval on the phone must continue the same operation.");
    }

    private static void DeclinedNetworkFallsBackWithUsbDebuggingWarning()
    {
        using var context = new Context(34);
        context.Phone.Set("untrusted-network", "1");
        context.Phone.Set("prompt-declined", "1");
        context.RequireFallback(context.Prepare());
        context.Phone.Set("usb", "0");
        Require(context.Adb.GetDevices(false).Count == 0, "The fixture must reproduce the reported 5555 disconnect.");
    }

    private static void UnsavedKeyFallsBackAndRestoresWirelessDebugging()
    {
        using var context = new Context(34);
        context.Phone.Set("key-not-saved", "1");
        context.RequireFallback(context.Prepare());
        Require(!context.Phone.WirelessDebugging, "A failed attempt must not leave Wireless debugging on.");
    }

    private static void FallbackKeepsWirelessDebuggingTheUserHadEnabled()
    {
        using var context = new Context(34);
        context.Phone.Set("key-not-saved", "1");
        context.Phone.Set("wifi", "1");
        context.RequireFallback(context.Prepare());
        Require(context.Phone.WirelessDebugging, "The user's own Wireless debugging choice must be kept.");
    }

    private static void OlderAndroidUsesTcpIpWithoutTouchingWirelessDebugging()
    {
        using var context = new Context(29);
        context.RequireFallback(context.Prepare());
        Require(!context.Phone.Get("commands").Contains("adb_wifi_enabled"),
            "Android 10 and older have no Wireless debugging setting.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Context : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "dxm-wireless-" + Guid.NewGuid().ToString("N"));
        private readonly ProcessRunner _runner;
        internal readonly FakeWirelessPhone.State Phone;
        internal readonly AppSettings Settings = AppSettings.CreateDefault();
        internal readonly AdbService Adb;
        internal readonly WirelessAdbService Wireless;

        internal Context(int sdk)
        {
            var phone = Path.Combine(_directory, "phone");
            Directory.CreateDirectory(phone);
            Environment.SetEnvironmentVariable(FakeWirelessPhone.Variable, phone);
            Phone = new FakeWirelessPhone.State(phone);
            Phone.Set("usb", "1");
            Phone.Set("sdk", sdk.ToString());
            var log = new LogService();
            _runner = new ProcessRunner(log);
            Adb = new AdbService(Environment.ProcessPath, 15000, _runner, log);
            Wireless = new WirelessAdbService(Adb, new SettingsService(log, _directory), Settings, log)
            {
                WirelessDebuggingWaitMs = 4000,
                DirectMdnsQuery = (hosts, timeout) =>
                    Phone.WirelessDebugging && Phone.AdbdRunning && hosts.Contains(FakeWirelessPhone.Host)
                        ? new[] { new AdbMdnsServiceRecord("adb-PHONEA-yIgULk", "_adb-tls-connect._tcp",
                            FakeWirelessPhone.Host, int.Parse(Phone.TlsPort)) }
                        : new AdbMdnsServiceRecord[0]
            };
        }

        internal WirelessConnectionResult Prepare() =>
            Wireless.EnableFromUsbForDevice(Identity, FakeWirelessPhone.Usb, "", 5555, true);

        internal void SkipReconnectCooldown() => typeof(WirelessAdbService)
            .GetField("_nextReconnectAttemptUtc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(Wireless, DateTime.MinValue);

        internal void RequireFallback(WirelessConnectionResult result)
        {
            Require(result.Success && result.Endpoint == TcpIp, "The TCP/IP method must remain available: " + result.Message);
            Require(result.Message == LocalizationService.Get("Wireless.ConnectedNeedsUsbDebugging"),
                "The fallback must say that it depends on USB debugging.");
        }

        public void Dispose()
        {
            _runner.BeginShutdown();
            Environment.SetEnvironmentVariable(FakeWirelessPhone.Variable, null);
            Directory.Delete(_directory, true);
        }
    }
}
