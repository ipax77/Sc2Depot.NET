using System.Diagnostics.CodeAnalysis;
using BenchmarkDotNet.Attributes;

namespace Sc2Depot.Benchmarks;

/// <summary>Measures bounded XML decoding without filesystem I/O.</summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class LocalizationBenchmarks
{
    private byte[] payload = [];
    private byte[] queuePayload = [];

    /// <summary>Loads the preserved S2ML fixture outside timing.</summary>
    [GlobalSetup]
    public void LoadFixture()
    {
        payload = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "localization",
            "5c64cd37b25a3a570c01202e6fc3d5a37ad00a31d8fc1f5f4acdc6bd98aa69a0.s2ml"));
        queuePayload = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "matchmaker-localization",
            "9391ad55c3a496b0a921644ead7920af3054735da892bb08364d2fa4cbc73cbb.s2ql"));
    }

    /// <summary>Parses an existing S2ML table to detect shared-reader regressions.</summary>
    /// <returns>The decoded table.</returns>
    [Benchmark]
    public S2mlStringTable ParseS2ml()
    {
        using MemoryStream stream = new(payload);
        return S2mlStringTable.Parse(stream);
    }

    /// <summary>Parses the real English tournament queue table.</summary>
    /// <returns>The decoded table.</returns>
    [Benchmark]
    public S2qlStringTable ParseS2ql()
    {
        using MemoryStream stream = new(queuePayload);
        return S2qlStringTable.Parse(stream);
    }
}
