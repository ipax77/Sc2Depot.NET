using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using BenchmarkDotNet.Attributes;

namespace Sc2GameSummary.Benchmarks;

/// <summary>
/// Exercises the benchmark runner; parser performance benchmarks begin with S03.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal",
    Justification = "BenchmarkDotNet generates a separate assembly that accesses this benchmark type.")]
public class RunnerSmokeBenchmarks
{
    private readonly byte[] payload = new byte[1024];

    /// <summary>Hashes a fixed buffer to exercise timing and allocation reporting.</summary>
    /// <returns>The SHA-256 digest.</returns>
    [Benchmark]
    public byte[] HashPayload() => SHA256.HashData(payload);
}
