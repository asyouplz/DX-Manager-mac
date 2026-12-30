namespace DexManager.ServiceTests;

// One phone for complete DeX starts: adb, the hidden-DeX helper and scrcpy.
// Overlay displays appear only after overlay_display_devices has been set.
internal static class FakeDexPhone
{
    internal const string Variable = "DXM_TEST_FAKE_DEX_PHONE";
    internal const string Serial = "dxm-test-dex";
    internal const int HiddenDisplay = 41;

    internal static int Run(string[] args)
    {
        var directory = Environment.GetEnvironmentVariable(Variable);
        var command = string.Join(" ", args);
        if (args[0] == "--version") { Console.WriteLine("scrcpy 5.0.1\n - SDL: 3.4.18 / 3.4.18"); return 0; }
        if (args.Any(arg => arg == "--display-id" || arg.StartsWith("--new-display")))
        {
            Record(directory, "SCRCPY|" + command);
            Thread.Sleep(60000);
            return 0;
        }
        Record(directory, "ADB|" + command);
        if (args[0] == "devices")
        {
            Console.WriteLine("List of devices attached");
            if (!File.Exists(Path.Combine(directory, "offline"))) Console.WriteLine(Serial + "\tdevice");
            return 0;
        }
        if (args[0] != "-s" || args[1] != Serial) return 0;
        if (File.Exists(Path.Combine(directory, "offline"))) return 1;
        var overlay = Path.Combine(directory, "overlay");
        var shell = string.Join(" ", args.Skip(2));
        if (shell == "get-state") Console.WriteLine("device");
        else if (shell == "shell getprop ro.serialno") Console.WriteLine("DEXPHONE");
        else if (shell == "shell settings get global overlay_display_devices")
            Console.WriteLine(File.Exists(overlay) ? File.ReadAllText(overlay) : "null");
        else if (shell.StartsWith("shell settings delete global overlay_display_devices")) File.Delete(overlay);
        else if (shell.Contains("com.dxmanager.loopback.Main"))
        {
            Console.WriteLine("DXM_LOOPBACK_READY " + HiddenDisplay);
            Console.Out.Flush();
            string line;
            while ((line = Console.ReadLine()) != null)
                if (line.StartsWith("STOP ")) { Record(directory, "HELPER_STOP"); return 0; }
            Record(directory, "HELPER_EOF");
        }
        return 0;
    }

    private static void Record(string directory, string line)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { File.AppendAllText(Path.Combine(directory, "log"), line + "\n"); return; }
            catch (IOException) when (attempt < 50) { Thread.Sleep(10); }
        }
    }
}
