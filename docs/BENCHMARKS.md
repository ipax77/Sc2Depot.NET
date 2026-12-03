# Parser benchmarks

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

## S05 initial structural measurement — 3 December 2026

`StructuralDecodingBenchmarks` decodes all 15 roots of each real fixture into the
complete raw node tree, preserving bytes, unknown fields, and missing-field
records. `DecodePayload` starts from already inflated memory; `InflateAndDecode`
starts from the complete compressed container and retains its owned payload.
File I/O, fixture selection, and lazy loading/indexing of the pinned schema occur
in `GlobalSetup`, outside measurement. These are warm-schema costs with default
resource limits and schema bounds disabled, without JSON or semantic projection.

Environment and ShortRun settings match the S03 measurement above. One launch,
three warmups, and three measurements are preliminary; confidence intervals are
wide. The run was made during development, with formatting/build activity during
parts of the run, so repeat on an otherwise-idle machine before performance
decisions. Do not infer the incremental cost of inflation by subtracting these
independent measurements or interpret small differences between fixtures.

| Fixture | Decode mean | Decode std. dev. | Decode allocation | Inflate + decode mean | Std. dev. | Allocation |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| eu-commanders | 17.16 ms | 0.076 ms | 17.82 MiB | 17.19 ms | 0.052 ms | 18.00 MiB |
| eu-pax-11256 | 17.23 ms | 0.297 ms | 17.82 MiB | 17.16 ms | 0.013 ms | 18.00 MiB |
| eu-pax-11257 | 17.66 ms | 0.291 ms | 17.82 MiB | 17.59 ms | 0.360 ms | 18.00 MiB |
| eu-talv-example | 17.73 ms | 0.166 ms | 17.82 MiB | 17.83 ms | 0.210 ms | 18.00 MiB |
| us-commanders | 17.02 ms | 0.371 ms | 17.80 MiB | 17.45 ms | 0.437 ms | 17.98 MiB |

Allocation is cumulative managed memory per operation, not retained tree size or
peak process memory; it includes transient decoder allocations and excludes
native zlib memory. Schema initialization cost is excluded. No prior complete
decoding benchmark exists, and no numeric regression threshold is established.

The established container benchmark was rerun in the same invocation; its code
is unchanged. Allocation matches S03 at the reported precision. Timing variation
with the same code reinforces the need for repeatable full runs before claims:

| Fixture | S03 mean | S05 rerun mean | Rerun std. dev. | Allocated per operation |
| --- | ---: | ---: | ---: | ---: |
| eu-commanders | 215.6 µs | 174.7 µs | 8.16 µs | 188.78 KiB |
| eu-pax-11256 | 191.1 µs | 171.5 µs | 12.90 µs | 188.79 KiB |
| eu-pax-11257 | 172.6 µs | 169.4 µs | 10.40 µs | 188.86 KiB |
| eu-talv-example | 186.3 µs | 173.1 µs | 11.85 µs | 188.89 KiB |
| us-commanders | 175.2 µs | 169.3 µs | 10.77 µs | 188.54 KiB |

Reproduce the combined run after a Release build:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s05
```

All 15 measurements completed. Reports are ignored under
`artifacts/benchmarks/s05/results/`, including
`Sc2GameSummary.Benchmarks.StructuralDecodingBenchmarks-report-github.md` and
`Sc2GameSummary.Benchmarks.ContainerBenchmarks-report-github.md`. CI's existing
wildcard Dry job automatically includes the ten new structural benchmarks;
a hosted run has not yet been observed.

## S06 typed parsing measurement — 3 December 2026

`StructuralDecodingBenchmarks.ParseTypedSummary` calls the public byte-memory
parser on a complete container. This includes validation, inflation, full BSN
decoding, and typed map/player/result views with all raw roots retained. Schema
initialization and file I/O remain outside measurement. It does not measure the
stream overload's compressed buffering, later raw-view traversal, or localization.

The environment and ShortRun settings match S05: SDK 10.0.403, runtime 10.0.15,
BenchmarkDotNet 0.15.8, one launch, three warmups, and three measured iterations.
No additional builds or test runs were launched during measurement. These remain
preliminary observations with wide confidence intervals, not regression thresholds.

| Fixture | Typed parse mean | Standard deviation | Allocated per operation |
| --- | ---: | ---: | ---: |
| eu-commanders | 17.83 ms | 0.189 ms | 18.02 MiB |
| eu-pax-11256 | 17.60 ms | 0.086 ms | 18.02 MiB |
| eu-pax-11257 | 17.24 ms | 0.271 ms | 18.02 MiB |
| eu-talv-example | 17.63 ms | 0.064 ms | 18.02 MiB |
| us-commanders | 17.47 ms | 0.294 ms | 18.00 MiB |

The two established structural methods were rerun in the same invocation. Their
implementation is unchanged; allocation matches S05 at the reported precision
(17.80–17.82 MiB decode-only; 17.98–18.00 MiB with inflation). Timing differences
are noisy; they do not establish a speedup, slowdown, or exact projection overhead.

| Fixture | S05 decode mean | S06 decode mean (std. dev.) | S05 inflate + decode mean | S06 inflate + decode mean (std. dev.) |
| --- | ---: | ---: | ---: | ---: |
| eu-commanders | 17.16 ms | 17.73 ms (0.486 ms) | 17.19 ms | 17.54 ms (0.154 ms) |
| eu-pax-11256 | 17.23 ms | 17.34 ms (0.189 ms) | 17.16 ms | 17.10 ms (0.993 ms) |
| eu-pax-11257 | 17.66 ms | 17.36 ms (0.297 ms) | 17.59 ms | 17.40 ms (0.390 ms) |
| eu-talv-example | 17.73 ms | 16.31 ms (0.251 ms) | 17.83 ms | 17.81 ms (0.150 ms) |
| us-commanders | 17.02 ms | 16.82 ms (0.453 ms) | 17.45 ms | 16.53 ms (1.101 ms) |

All 15 measurements completed using:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s06
```

The report is ignored at
`artifacts/benchmarks/s06/results/Sc2GameSummary.Benchmarks.StructuralDecodingBenchmarks-report-github.md`.
Managed allocations are cumulative per operation, not retained size. The existing
CI wildcard Dry job includes the five typed-parser cases automatically; a hosted
run has not yet been observed.
