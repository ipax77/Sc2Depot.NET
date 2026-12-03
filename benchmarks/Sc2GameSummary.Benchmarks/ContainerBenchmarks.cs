using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using Sc2GameSummary.Containers;

namespace Sc2GameSummary.Benchmarks;

/// <summary>Measures validation and inflation of each real S2GS container, excluding file I/O.</summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class ContainerBenchmarks
{
    private byte[] container = [];

    /// <summary>Gets or sets the acquisition manifest's sample label.</summary>
    [Params("eu-talv-example", "us-commanders", "eu-commanders", "eu-pax-11256", "eu-pax-11257")]
    public string Sample { get; set; } = "eu-talv-example";

    /// <summary>Loads the compressed fixture once, outside measurement.</summary>
    [GlobalSetup]
    public void LoadFixture()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        JsonElement sample = manifest.RootElement.GetProperty("samples").EnumerateArray()
            .Single(entry => string.Equals(entry.GetProperty("label").GetString(), Sample, StringComparison.Ordinal));
        string file = sample.GetProperty("file").GetString() ?? throw new InvalidDataException("Missing fixture filename.");
        container = File.ReadAllBytes(Path.Combine(directory, file));
    }

    /// <summary>Validates and inflates one complete container.</summary>
    /// <returns>The owned inflated payload.</returns>
    [Benchmark]
    public byte[] ReadContainer() => ZpmcContainerReader.Read(container);
}
