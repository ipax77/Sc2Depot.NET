using System.Diagnostics.CodeAnalysis;
using BenchmarkDotNet.Attributes;

namespace Sc2GameSummary.Benchmarks;

/// <summary>Measures richer views with 128 real build-order events across two original slots.</summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class BuildOrderBenchmarks
{
    private byte[] container = [];
    private GameSummary summary = null!;

    /// <summary>Loads the preserved co-op fixture and warms parsing outside measurement.</summary>
    [GlobalSetup]
    public void LoadFixture()
    {
        container = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "build-order",
            "d0ad1493a5352501b827ebd4466508b46a739f430260e543890febddc5bfad1b.s2gs"));
        summary = GameSummaryParser.Parse(container);
        if (summary.Statistics.CreateViews().BuildOrders.Sum(build => build.Entries.Count) != 128)
        {
            throw new InvalidDataException("The benchmark requires the verified 128-event fixture.");
        }
    }

    /// <summary>Constructs groups, graphs, and sorted build orders from already parsed statistics.</summary>
    /// <returns>The richer views retaining original sources.</returns>
    [Benchmark]
    public SummaryStatisticViews CreateViews() => summary.Statistics.CreateViews();

    /// <summary>Inflates, decodes, projects, and creates richer views from the complete container.</summary>
    /// <returns>The richer views retaining parsed statistics.</returns>
    [Benchmark]
    public SummaryStatisticViews ParseSummaryAndViews() => GameSummaryParser.Parse(container).Statistics.CreateViews();
}
