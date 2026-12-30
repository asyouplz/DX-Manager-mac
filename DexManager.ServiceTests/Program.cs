
namespace DexManager.ServiceTests;

internal static class Program
{
    private static int Main(string[] args)
    {
        // The same executable also stands in for adb, the phone and scrcpy.
        if (args.Length > 0 && Environment.GetEnvironmentVariable(FakeDexPhone.Variable) != null)
            return FakeDexPhone.Run(args);
        if (args.Length > 0 && Environment.GetEnvironmentVariable(FakeWirelessPhone.Variable) != null)
            return FakeWirelessPhone.Run(args);
        if (args.Length > 0 && args[0] == "-s") return FakeAdb.Run(args);

        var loopback = LoopbackProtocolTests.All.Concat(LoopbackLifecycleTests.All);
        // The suites share no state, so each can run in its own process.
        var tests = (args.FirstOrDefault() switch
        {
            null => loopback.Concat(WirelessDebuggingTests.All).Concat(DexStartTests.All),
            "loopback" => loopback,
            "wireless" => WirelessDebuggingTests.All,
            "dex" => DexStartTests.All,
            _ => throw new ArgumentException("Unknown test suite: " + args[0])
        }).ToArray();
        var failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test();
                Console.WriteLine("PASS " + test.Method.Name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.Error.WriteLine("FAIL " + test.Method.Name + ": " + ex);
            }
        }
        Console.WriteLine($"Mac service regression tests: {tests.Length - failed}/{tests.Length} passed.");
        return failed == 0 ? 0 : 1;
    }
}
