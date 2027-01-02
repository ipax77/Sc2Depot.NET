using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using Sc2Depot.Bsn;
using Sc2Depot.Containers;

namespace Sc2Depot.Benchmarks;

/// <summary>Measures complete structural decoding with a warm schema and without file I/O.</summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class StructuralDecodingBenchmarks
{
    private byte[] container = [];
    private byte[] payload = [];

    /// <summary>Gets or sets the acquisition manifest's sample label.</summary>
    [Params("eu-talv-example", "us-commanders", "eu-commanders", "eu-pax-11256", "eu-pax-11257")]
    public string Sample { get; set; } = "eu-talv-example";

    /// <summary>Loads the input, inflates the decode-only payload, and warms the pinned schema.</summary>
    [GlobalSetup]
    public void LoadFixture()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        JsonElement sample = manifest.RootElement.GetProperty("samples").EnumerateArray()
            .Single(entry => string.Equals(entry.GetProperty("label").GetString(), Sample, StringComparison.Ordinal));
        string file = sample.GetProperty("file").GetString() ?? throw new InvalidDataException("Missing fixture filename.");
        container = File.ReadAllBytes(Path.Combine(directory, file));
        payload = ZpmcContainerReader.Read(container);
        _ = BsnSchema.LoadPinned();
    }

    /// <summary>Decodes every BSN root from an already inflated payload.</summary>
    /// <returns>The complete structural tree, exposed as object for public benchmark access.</returns>
    [Benchmark]
    public object DecodePayload() => S2gsStructuralReader.ReadPayload(payload);

    /// <summary>Validates/inflates a container and decodes every BSN root.</summary>
    /// <returns>The complete structural tree and owned inflated payload.</returns>
    [Benchmark]
    public object InflateAndDecode() => S2gsStructuralReader.Read(container);

    /// <summary>Parses a complete container and constructs typed views and statistics with all raw roots retained.</summary>
    /// <returns>The owned typed summary.</returns>
    [Benchmark]
    public GameSummary ParseTypedSummary() => GameSummaryParser.Parse(container);

    /// <summary>Parses a complete summary and materializes its lobby attributes.</summary>
    /// <returns>The definitions, working-set instances and recorded selections.</returns>
    [Benchmark]
    public SummaryLobbyAttributes ParseSummaryAndLobbyAttributes() => GameSummaryParser.Parse(container).LobbyAttributes;

    /// <summary>Parses a complete summary and constructs the optional score/graph/build-order views.</summary>
    /// <returns>The richer views, retaining their underlying source statistics.</returns>
    [Benchmark]
    public SummaryStatisticViews ParseSummaryAndViews() => GameSummaryParser.Parse(container).Statistics.CreateViews();
}
