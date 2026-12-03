# Container benchmarks

## S03 initial measurement — 3 December 2026

`ContainerBenchmarks.ReadContainer` validates the complete header and inflates one
real S2GS container into an owned byte array. File reads and fixture selection
happen in `GlobalSetup`, outside measurement. All five inputs are exercised with
the default 16 MiB compressed and inflated limits. This does not measure BSN
decoding, semantic models, or end-to-end file I/O.

Environment: Windows 11 (10.0.26300.9711), Intel Core i9-12900K, .NET SDK 10.0.403,
.NET runtime 10.0.15 x64 RyuJIT, workstation GC, BenchmarkDotNet 0.15.8. The ShortRun
job used one launch, three warmup iterations, and three measured iterations.

| Fixture | Mean | Standard deviation | Allocated per operation |
| --- | ---: | ---: | ---: |
| eu-commanders | 215.6 µs | 11.85 µs | 188.78 KiB |
| eu-pax-11256 | 191.1 µs | 1.61 µs | 188.79 KiB |
| eu-pax-11257 | 172.6 µs | 9.09 µs | 188.86 KiB |
| eu-talv-example | 186.3 µs | 15.70 µs | 188.89 KiB |
| us-commanders | 175.2 µs | 8.96 µs | 188.54 KiB |

Allocations include the returned payload, which is approximately 193 kB. Native
zlib memory is not included in BenchmarkDotNet's managed allocation measurements.
The small iteration count produces wide confidence intervals; these are initial
observations, not stable regression thresholds or evidence that one fixture is
intrinsically faster than another. Repeat full runs on the same otherwise-idle
machine before making performance claims. There was no prior container benchmark
to compare with; the S01 SHA-256 smoke workload is unrelated.

From the repository root, after a Release build:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s03
```

Omit `--job Short` for the default full measurement job. Generated CSV, HTML,
Markdown, and logs remain under ignored `artifacts/`. The initial report is
`artifacts/benchmarks/s03/results/Sc2GameSummary.Benchmarks.ContainerBenchmarks-report-github.md`.
CI uses `--job Dry` for execution checks only; its timing is not a baseline.
