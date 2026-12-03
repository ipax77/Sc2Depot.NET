using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Sc2GameSummary.Bsn;

namespace Sc2GameSummary.Benchmarks;

// Small, matched wall-clock harness for tools/performance/compare.py; not a BDN replacement.
internal static class PythonComparison
{
    internal static int Run(string[] args)
    {
        string fixture = args[0];
        string mode = args[1];
        byte[] bytes = File.ReadAllBytes(fixture);
        int expectedRoots = int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
        int expectedEvents = int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
        S2gsStructure structure = S2gsStructuralReader.Read(bytes);
        SummaryStatisticViews views = GameSummaryParser.Parse(bytes).Statistics.CreateViews();
        if (structure.Roots.Length != expectedRoots || structure.ConsumedBytes != structure.Payload.Length
            || views.BuildOrders.Sum(build => build.Entries.Count) != expectedEvents)
        {
            throw new InvalidDataException("Comparison fixture failed validation.");
        }

        Func<object> operation = mode switch
        {
            "structure" => () => S2gsStructuralReader.Read(bytes),
            "views" => () => GameSummaryParser.Parse(bytes).Statistics.CreateViews(),
            _ => throw new ArgumentException("Unknown comparison mode."),
        };
        for (int index = 0; index < 5; index++)
        {
            GC.KeepAlive(operation());
        }

        double[] milliseconds = new double[7];
        for (int batch = 0; batch < milliseconds.Length; batch++)
        {
            long start = Stopwatch.GetTimestamp();
            for (int iteration = 0; iteration < 5; iteration++)
            {
                GC.KeepAlive(operation());
            }

            milliseconds[batch] = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 5;
        }

        Console.WriteLine(JsonSerializer.Serialize(new
        {
            runtime = RuntimeInformation.FrameworkDescription,
            affinity = OperatingSystem.IsWindows() ? Process.GetCurrentProcess().ProcessorAffinity.ToInt64() : 0,
            mode,
            milliseconds,
            roots = expectedRoots,
            events = expectedEvents,
        }));
        return 0;
    }
}
