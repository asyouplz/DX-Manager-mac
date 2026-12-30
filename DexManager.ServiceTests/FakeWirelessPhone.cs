namespace DexManager.ServiceTests;

// Models one phone as files so that separate fake ADB processes share its state.
// Behavior follows an SM-S942N (Android 17) checked on 2026-12-30: turning off USB
// debugging stops adbd although Wireless debugging still shows as on, and only
// switching Wireless debugging off and on starts it again, on another port.
internal static class FakeWirelessPhone
{
    internal const string Variable = "DXM_TEST_FAKE_WIRELESS_PHONE";
    internal const string Usb = "dxm-test-usb";
    internal const string Host = "192.0.2.45";
    internal const int TlsPort = 37123;
    internal const int RestartedTlsPort = 41234;

    internal static int Run(string[] args)
    {
        var phone = new State(Environment.GetEnvironmentVariable(Variable));
        phone.Append("commands", string.Join(" ", args));
        if (args[0] == "start-server") return 0;
        if (args[0] == "mdns") { Console.WriteLine("List of discovered mdns services"); return 0; }
        if (args[0] == "devices")
        {
            Console.WriteLine("List of devices attached");
            if (phone.UsbDebugging) Console.WriteLine(Usb + "\tdevice");
            foreach (var endpoint in phone.Lines("connected").Where(phone.IsServed))
                Console.WriteLine(endpoint + "\tdevice");
            return 0;
        }
        if (args[0] == "connect")
        {
            if (!phone.IsServed(args[1]) || (args[1].EndsWith(":" + phone.TlsPort) && phone.Has("key-not-saved")))
            {
                Console.WriteLine("failed to connect to " + args[1]);
                return 1;
            }
            phone.Append("connected", args[1]);
            Console.WriteLine("connected to " + args[1]);
            return 0;
        }
        if (args[0] == "disconnect")
        {
            phone.Set("connected", string.Join("\n", phone.Lines("connected").Where(x => x != args[1])));
            return 0;
        }
        if (args[0] != "-s") return 90;
        if (args[1] == Usb ? !phone.UsbDebugging : !phone.IsServed(args[1])) return 91;
        var command = string.Join(" ", args.Skip(2));
        if (command.StartsWith("tcpip ")) { phone.Set("tcpip", command.Substring(6)); return 0; }
        switch (command)
        {
            case "shell getprop ro.serialno": Console.WriteLine("PHONEA"); return 0;
            case "shell getprop ro.build.version.sdk": Console.WriteLine(phone.Get("sdk")); return 0;
            case "shell ip route":
                Console.WriteLine("192.0.2.0/24 dev wlan0 proto kernel scope link src " + Host); return 0;
            case "shell getprop service.adb.tls.port":
                Console.WriteLine(phone.WirelessDebugging && !phone.Has("port-hidden") ? phone.TlsPort : ""); return 0;
            case "shell dumpsys adb | grep -a -o 'tls_port=[0-9]*'":
                if (phone.WirelessDebugging) Console.WriteLine("tls_port=" + phone.TlsPort);
                return 0;
            case "shell settings get global adb_wifi_enabled":
                // The user approves the new network a few polls after the request.
                if (phone.Has("prompt-open"))
                {
                    phone.Append("prompt-polls", Guid.NewGuid().ToString("N"));
                    if (phone.Lines("prompt-polls").Length >= 2 && !phone.Has("prompt-declined"))
                    {
                        phone.Set("wifi", "1");
                        phone.Delete("prompt-open");
                    }
                }
                Console.WriteLine(phone.WirelessDebugging ? "1" : "0"); return 0;
            case "shell settings put global adb_wifi_enabled 1":
                phone.Set(phone.Has("untrusted-network") ? "prompt-open" : "wifi", "1"); return 0;
            case "shell settings put global adb_wifi_enabled 0": phone.Set("wifi", "0"); return 0;
        }
        Console.Error.WriteLine("Unexpected fake ADB command: " + command);
        return 92;
    }

    internal sealed class State
    {
        private readonly string _directory;
        internal State(string directory) { _directory = directory; }
        internal bool UsbDebugging => Get("usb") == "1";
        internal bool WirelessDebugging => Get("wifi") == "1";
        internal string TlsPort => Has("tls-port") ? Get("tls-port") : FakeWirelessPhone.TlsPort.ToString();
        internal bool AdbdRunning => (UsbDebugging || WirelessDebugging) && !Has("adbd-stopped");
        internal void TurnOffUsbDebugging()
        {
            Set("usb", "0");
            Set("adbd-stopped", "1");
            Set("connected", "");
        }
        internal void SwitchWirelessDebuggingOffAndOn()
        {
            Set("wifi", "1");
            Set("tls-port", RestartedTlsPort.ToString());
            Delete("adbd-stopped");
        }
        internal bool Has(string name) => File.Exists(Path.Combine(_directory, name));
        internal string Get(string name) => Has(name) ? File.ReadAllText(Path.Combine(_directory, name)).Trim() : "";
        internal string[] Lines(string name) => Get(name).Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        internal void Set(string name, string value) => File.WriteAllText(Path.Combine(_directory, name), value);
        internal void Append(string name, string value) => File.AppendAllText(Path.Combine(_directory, name), value + "\n");
        internal void Delete(string name) => File.Delete(Path.Combine(_directory, name));
        internal bool IsServed(string endpoint) => AdbdRunning &&
            ((WirelessDebugging && endpoint == Host + ":" + TlsPort) ||
             (Has("tcpip") && endpoint == Host + ":" + Get("tcpip")));
    }
}
