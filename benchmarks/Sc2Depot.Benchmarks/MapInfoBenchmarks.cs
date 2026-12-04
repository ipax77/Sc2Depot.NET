using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using Sc2Depot.Bsn;

namespace Sc2Depot.Benchmarks;

/// <summary>Compares borrowed structural decoding with the public owned S2MI result, excluding file I/O.</summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class MapInfoBenchmarks
{
    private byte[] payload = [];

    /// <summary>Gets or sets the preserved S13 fixture label.</summary>
    [Params("eu-official-mod", "cn-legacy-suffix", "eu-long-name", "eu-direct-strike")]
    public string Sample { get; set; } = "eu-official-mod";

    /// <summary>Loads and verifies the unchanged input and warms the base schema outside timing.</summary>
    [GlobalSetup]
    public void LoadFixture()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "map-info");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        JsonElement entry = manifest.RootElement.GetProperty("samples").EnumerateArray()
            .Single(sample => string.Equals(sample.GetProperty("label").GetString(), Sample, StringComparison.Ordinal));
        payload = File.ReadAllBytes(Path.Combine(directory, entry.GetProperty("file").GetString()!));
        MapInfo info = MapInfoParser.Parse(payload, new() { AllowLegacyTrailingByte = true });
        if (payload.Length != entry.GetProperty("bytes").GetInt32()
            || Convert.ToHexStringLower(SHA256.HashData(payload)) != entry.GetProperty("sha256").GetString()
            || Convert.ToHexStringLower(info.TrailingBytes.Span) != entry.GetProperty("trailingHex").GetString()
            || info.ConsumedBytes + info.TrailingBytes.Length != payload.Length)
        {
            throw new InvalidDataException("Map-information benchmark fixture failed validation.");
        }
    }

    /// <summary>Decodes a complete single root while borrowing the input memory.</summary>
    /// <returns>The raw BSN root, exposed as object for benchmark access.</returns>
    [Benchmark(Baseline = true)]
    public object DecodeBorrowedPayload() => S2miStructuralReader.ReadPayload(payload, allowLegacyTrailingByte: true);

    /// <summary>Copies the input, decodes its root, and constructs the public metadata and raw views.</summary>
    /// <returns>The owned public map information document.</returns>
    [Benchmark]
    public MapInfo ParseOwnedInfo() => MapInfoParser.Parse(payload, new() { AllowLegacyTrailingByte = true });
}
