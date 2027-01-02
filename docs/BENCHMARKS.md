# Parser benchmarks

The earliest recorded measurements predate the rename to `Sc2Depot.NET`. Original report
filenames below retain `Sc2GameSummary`; commands use the current `Sc2Depot`
project paths. These are historical measurements, not new performance claims.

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
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s03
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
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s05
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
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s06
```

The report is ignored at
`artifacts/benchmarks/s06/results/Sc2GameSummary.Benchmarks.StructuralDecodingBenchmarks-report-github.md`.
Managed allocations are cumulative per operation, not retained size. The existing
CI wildcard Dry job includes the five typed-parser cases automatically; a hosted
run has not yet been observed.

## S07 statistics measurement — 3 December 2026

`ParseTypedSummary` now eagerly projects all statistic definitions, instances,
slot series, and samples, then constructs the complete namespace/ID index. The
same five fixtures and three benchmark methods were rerun with the S06 environment
and ShortRun settings (one launch, three warmups, three measured iterations).
File I/O, schema initialization, stream buffering, and later raw-view traversal
remain outside measurement. No other builds or tests were launched during the run.

| Fixture | S06 typed mean | S07 typed mean | S07 std. dev. | S06 allocation | S07 allocation |
| --- | ---: | ---: | ---: | ---: | ---: |
| eu-commanders | 17.83 ms | 19.36 ms | 0.139 ms | 18.02 MiB | 19.29 MiB |
| eu-pax-11256 | 17.60 ms | 19.73 ms | 0.265 ms | 18.02 MiB | 19.29 MiB |
| eu-pax-11257 | 17.24 ms | 19.60 ms | 0.065 ms | 18.02 MiB | 19.38 MiB |
| eu-talv-example | 17.63 ms | 19.45 ms | 0.520 ms | 18.02 MiB | 19.29 MiB |
| us-commanders | 17.47 ms | 19.96 ms | 0.599 ms | 18.00 MiB | 19.27 MiB |

The additional managed allocation includes the statistics views, transient
projection/grouping data, and the index. Allocation is cumulative per operation,
not retained memory or peak usage. Timings are preliminary and confidence intervals
are wide; this comparison does not isolate a precise statistics-only time cost.
No regression thresholds are established.

The unchanged structural methods completed as controls. Their managed allocations
match S06 at reported precision: 17.80–17.82 MiB decode-only and 17.98–18.00 MiB
with inflation. Compare the S06 table above for the previous timing observations.

| Fixture | Decode mean | Std. dev. | Inflate + decode mean | Std. dev. |
| --- | ---: | ---: | ---: | ---: |
| eu-commanders | 17.72 ms | 0.202 ms | 17.23 ms | 0.339 ms |
| eu-pax-11256 | 17.61 ms | 0.228 ms | 17.80 ms | 0.357 ms |
| eu-pax-11257 | 16.90 ms | 0.272 ms | 17.63 ms | 0.943 ms |
| eu-talv-example | 17.82 ms | 0.379 ms | 17.66 ms | 0.355 ms |
| us-commanders | 17.12 ms | 0.205 ms | 17.39 ms | 0.262 ms |

All 15 measurements completed using:

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s07
```

The ignored report is
`artifacts/benchmarks/s07/results/Sc2GameSummary.Benchmarks.StructuralDecodingBenchmarks-report-github.md`.
CI's existing wildcard Dry job exercises the updated typed parser automatically;
a hosted run has not yet been observed.

## S08 localization metadata and richer views — 3 December 2026

All 20 ShortRun measurements completed on Windows 11 / i9-12900K, SDK 10.0.403,
.NET 10.0.15, BenchmarkDotNet 0.15.8 (one launch, three warmups, three measured
iterations). The existing structural methods are controls. `ParseTypedSummary`
now also projects parent relationships and original locale/file handles.
`ParseSummaryAndViews` additionally builds the optional group, graph, and build
selections. No S2ML parsing, resolver calls, file I/O, or cold schema loading is
included. The five real summaries have no build events, so the new benchmark
measures empty build selection rather than event-heavy sorting. No builds/tests
were launched during measurement; formatting verification overlapped startup.

| Fixture | S07 typed allocation | S08 typed mean (std. dev.) | S08 typed allocation | Parse + views mean (std. dev.) | Parse + views allocation |
| --- | ---: | ---: | ---: | ---: | ---: |
| eu-commanders | 19.29 MiB | 20.181 ms (0.1093 ms) | 19.55 MiB | 21.093 ms (0.7001 ms) | 19.90 MiB |
| eu-pax-11256 | 19.29 MiB | 11.530 ms (0.3011 ms) | 19.55 MiB | 12.794 ms (0.0715 ms) | 19.90 MiB |
| eu-pax-11257 | 19.38 MiB | 11.690 ms (0.0767 ms) | 19.55 MiB | 12.691 ms (0.2051 ms) | 19.90 MiB |
| eu-talv-example | 19.29 MiB | 11.594 ms (0.0855 ms) | 19.55 MiB | 21.343 ms (0.1639 ms) | 19.90 MiB |
| us-commanders | 19.27 MiB | 20.015 ms (0.3971 ms) | 19.53 MiB | 21.737 ms (0.2403 ms) | 19.88 MiB |

Allocations are cumulative managed allocations per operation, not retained or
peak memory. Richer views add about 0.35 MiB per operation over typed parsing in
this run. This comparison does not isolate a precise execution-time overhead.

The unmodified controls also showed a large timing discontinuity during this
run, so the faster observations must **not** be presented as a speedup. ShortRun
confidence intervals are wide; scheduling/system variability was not isolated.
A controlled longer run is required before drawing timing or regression-threshold
conclusions. Structural allocations remain unchanged at reported precision:
17.80–17.82 MiB decode-only; 17.98–18.00 MiB with inflation.

| Fixture | Decode mean (std. dev.) | Inflate + decode mean (std. dev.) |
| --- | ---: | ---: |
| eu-commanders | 17.721 ms (0.3874 ms) | 17.331 ms (0.6610 ms) |
| eu-pax-11256 | 17.489 ms (0.2829 ms) | 10.841 ms (0.6293 ms) |
| eu-pax-11257 | 10.365 ms (0.0691 ms) | 10.408 ms (0.0858 ms) |
| eu-talv-example | 10.325 ms (0.4037 ms) | 9.996 ms (0.0525 ms) |
| us-commanders | 17.203 ms (0.0184 ms) | 17.068 ms (0.5982 ms) |

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s08
```

The ignored report is
`artifacts/benchmarks/s08/results/Sc2GameSummary.Benchmarks.StructuralDecodingBenchmarks-report-github.md`.
CI's wildcard Dry job includes the richer-view cases; a hosted run has not yet
been observed. The reports label binary allocation units as MB; tables here use
MiB consistently with earlier measurements.

## S08 real build-order fixture — 3 December 2026

`BuildOrderBenchmarks` adds the independently verified Oblivion Express summary:
17 roots and 128 real build events across two slots. `CreateViews` starts with
already parsed statistics and includes group/graph selection plus build-entry
construction and sorting. `ParseSummaryAndViews` also inflates, decodes, and
projects the entire summary. Both exclude file I/O, localization, and cold schema
loading. Setup requires exactly 128 events before measurement begins.

Both ShortRun cases completed with SDK 10.0.403 / .NET 10.0.15, BenchmarkDotNet
0.15.8, Windows 11 / i9-12900K, one launch, three warmups, and three measured
iterations. No builds/tests or formatting checks ran during measurement.

| Method | Mean | Standard deviation | Allocated per operation |
| --- | ---: | ---: | ---: |
| CreateViews | 512.5 µs | 4.51 µs | 792.13 KiB |
| ParseSummaryAndViews | 38.0721 ms | 4.01551 ms | 23,987.93 KiB |

This is an additional workload, not a before/after parser comparison: no runtime
parsing code changed during real-fixture validation. The full-parse timing has a
very wide confidence interval and remains preliminary. Allocations are cumulative
managed allocations, not retained/peak memory. No regression threshold is inferred.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*BuildOrderBenchmarks*' --job Short --artifacts artifacts/benchmarks/s08-real
```

The ignored report is
`artifacts/benchmarks/s08-real/results/Sc2GameSummary.Benchmarks.BuildOrderBenchmarks-report-github.md`.
CI's existing wildcard Dry run includes both new cases; a hosted run has not yet
been observed.

## Python/.NET quick comparison — 3 December 2026

Compared the pinned Python reference (CPython 3.13.2, upstream revision
`47a4ad3951e36a66ecd78c12b98e0fd24a61e49f`) with the current Release library
(.NET 10.0.15 / SDK 10.0.403) on the same Windows 11 / i9-12900K machine.
Both processes were pinned to logical CPU 0 (affinity mask 1). No builds/tests
ran during measurement. .NET tiered compilation was disabled for this quick
experiment so optimized JIT code was used after warmup.

| Fixture / operation | Python median | .NET median | Python time / .NET time |
| --- | ---: | ---: | ---: |
| Direct Strike: inflate + structural decode | 77.93 ms | 12.79 ms | 6.09× |
| Co-op: inflate + structural decode | 88.39 ms | 16.24 ms | 5.44× |
| Direct Strike: parse + views | 108.44 ms | 18.55 ms | 5.85× |
| Co-op: parse + views | 122.83 ms | 32.89 ms | 3.73× |

The Direct Strike input is `eu-talv-example` (15 roots, no build events); co-op
is the S08 Oblivion Express fixture (17 roots, 128 build events). Both implementations
validate these counts outside timing. Structural measurements retain all decoded
roots and exclude named-JSON conversion in Python. The .NET path additionally
enforces its container/resource validation. Higher-level workflows are useful
application comparisons but have different output contracts: Python materializes
named dictionaries and applies its semantic filtering/aliases, whereas .NET
retains typed models and original samples. Neither loads localization files.

Each reported median covers 14 batch means, five operations each, across two
fresh-process passes with reversed runtime/fixture order. Each worker first runs
five warmup operations. Timing excludes startup, I/O, imports, schema loading,
and JSON-text serialization. GC remains enabled; output is consumed/discarded
on each operation. Individual batch-mean ranges were 72.67–87.67 vs 11.52–14.30 ms
for Direct Strike structure, 84.80–91.50 vs 14.19–17.21 ms for co-op structure,
104.80–115.73 vs 14.70–21.54 ms for Direct Strike views, and 120.67–134.19 vs
30.15–36.23 ms for co-op views (Python vs .NET). Both passes agreed on direction.

In this warm, single-core sample .NET took about one-sixth to one-fifth the time
for structural decoding, and one-sixth to one-quarter for the complete workflows.
This is not a universal language speed ratio, cold-start result, memory comparison,
or performance guarantee. Two fixtures and a short custom harness do not establish
regression thresholds; the existing BenchmarkDotNet measurements remain separate.

[Harness and reproduction commands](../tools/performance/README.md).
Raw batches, runtime versions, fixture/source hashes and configuration are in
`artifacts/benchmarks/python-comparison/results.json` (ignored local artifact).

## S11 map-header decoding — 3 December 2026

`MapHeaderBenchmarks` compares the new borrowed single-root structural reader
with the public `MapHeaderParser.Parse` byte overload, which additionally copies
the input and constructs metadata, ordered raw lists and locale views. This is
an initial comparison of two new S2MH operations, not a before/after speedup claim.
Existing S2GS decoding and shared BSN logic were not changed.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*MapHeaderBenchmarks*' --job Short --artifacts artifacts/benchmarks/s11
```

Local BenchmarkDotNet 0.15.8 ShortRun on Windows 11, Intel i9-12900K, SDK 10.0.403,
.NET 10.0.15 x64 RyuJIT, workstation GC: one launch, three warmups and three
measurement iterations per operation/fixture. Setup checks hashes and complete
consumption and warms the schema; timing excludes file I/O, schema loading,
localization resolution, and JSON export.

| S10 fixture | Borrowed mean | Public owned mean | Borrowed allocated | Public allocated |
| --- | ---: | ---: | ---: | ---: |
| `eu-multiple-variants` | 225.934 µs | 233.433 µs | 929.77 KiB | 943.87 KiB |
| `eu-small-mod` | 6.283 µs | 7.455 µs | 25.77 KiB | 29.19 KiB |
| `eu-small-mod-optionals` | 6.784 µs | 7.484 µs | 25.88 KiB | 29.28 KiB |
| `us-large-result-table` | 19.071 ms | 20.806 ms | 25,667.39 KiB | 26,110.52 KiB |

All eight measurements completed. Allocations cover the retained full tree and
temporary decoding work, not just file size or peak process memory. Public parsing
includes ownership and views, so the two operations have different contracts.
ShortRun's timing intervals are wide (the large public case has a 99.9% error
estimate of ±9.348 ms); these preliminary results establish no regression threshold
or throughput promise. No cold-start or stream-performance claim is made.
Generated logs and CSV/Markdown/HTML reports remain ignored under
`artifacts/benchmarks/s11/`.

## S13 map-information decoding — 3 December 2026

`MapInfoBenchmarks` compares borrowed structural decoding with public owned
S2MI parsing for the four preserved fixtures. Both paths explicitly allow the
single legacy suffix; setup checks file hashes/sizes and warms the schema.
File I/O, schema loading, linked-header fetching and JSON export are excluded.
No shared BSN, S2GS or S2MH decoding logic changed.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*MapInfoBenchmarks*' '*MapHeaderBenchmarks*' --job Short --artifacts artifacts/benchmarks/s13
```

All 16 ShortRun measurements completed on Windows 11 / Intel i9-12900K,
SDK 10.0.403 / .NET 10.0.15 x64 RyuJIT with BenchmarkDotNet 0.15.8, one launch,
three warmups and three measurement iterations. NuGet vulnerability lookup was
disabled for this local run (`$env:NuGetAudit = 'false'`) because the sandbox
could not reach the feed; test-host/build-host process communication also required
running the tool outside the sandbox. No repository validation policy was changed.

| S13 fixture | Borrowed mean | Public owned mean | Borrowed allocated | Public allocated |
| --- | ---: | ---: | ---: | ---: |
| `cn-legacy-suffix` | 4.320 µs | 5.906 µs | 12.72 KiB | 14.15 KiB |
| `eu-direct-strike` | 4.548 µs | 4.875 µs | 13.09 KiB | 14.58 KiB |
| `eu-long-name` | 6.247 µs | 4.816 µs | 13.16 KiB | 14.75 KiB |
| `eu-official-mod` | 5.171 µs | 5.718 µs | 13.30 KiB | 14.88 KiB |

The eight established S2MH comparison operations retained the S11 allocation
figures at reported precision: borrowed/public allocations of 929.77/943.87,
25.77/29.19, 25.88/29.28 and 25,667.39/26,110.52 KiB for the respective S11 cases.
Borrowed/public means were 356.570/398.480 µs, 7.362/9.275 µs, 7.605/8.930 µs,
and 21.859/24.412 ms. These timings are higher than S11; this run overlapped
development validation work and is not a controlled before/after timing comparison.

S2MI timing intervals are also wide (for example ±15.978 µs for the long-name
borrowed case), even reversing the expected owned/borrowed ordering in that case.
These are preliminary allocation/time observations, not a speedup, regression
threshold, cold-start result, stream benchmark, or throughput promise.
Generated reports remain ignored under `artifacts/benchmarks/s13/`.

## S15 matchmaker-header decoding — 3 December 2026

`MatchmakerHeaderBenchmarks` compares borrowed single-root BSN decoding with the
public owned S2QH byte overload for all four preserved fixtures. Setup checks
hashes, sizes and complete consumption and warms the schema. File I/O, schema
loading, linked resources, localization resolution and JSON export are excluded.
Shared BSN, S2GS, S2MH and S2MI parsing logic is unchanged.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*MatchmakerHeaderBenchmarks*' '*MapHeaderBenchmarks*' --job Short --artifacts artifacts/benchmarks/s15
```

All 16 ShortRun measurements completed on Windows 11 / Intel i9-12900K,
SDK 10.0.403 / .NET 10.0.15 x64 RyuJIT with BenchmarkDotNet 0.15.8, one launch,
three warmups and three measurement iterations. Local worker communication
required running outside the sandbox; NuGet audit lookup was disabled for the
benchmark's generated build (`$env:NuGetAudit = 'false'`).

| S15 fixture | Borrowed mean | Public owned mean | Borrowed allocated | Public allocated |
| --- | ---: | ---: | ---: | ---: |
| `commander-settings` | 118.11 µs | 129.81 µs | 419.29 KiB | 433.57 KiB |
| `eu-smallest` | 17.71 µs | 20.91 µs | 64.59 KiB | 74.63 KiB |
| `eu-tournament` | 62.39 µs | 60.54 µs | 157.30 KiB | 168.45 KiB |
| `us-large-map-pool` | 3.407 ms | 3.425 ms | 7,755.21 KiB | 7,839.86 KiB |

The established S2MH comparison means (borrowed/public) were 271.251/298.164 µs,
7.861/8.747 µs, 7.402/8.545 µs and 25.947/25.363 ms in S11 table order. Seven
allocation measurements matched the recorded S11/S13 values at reported precision.
The large borrowed case reported 26,881.42 KiB against the recorded 25,667.39 KiB;
its public owned case remained 26,110.52 KiB. A separate repeat is recorded below.

Repeating all four borrowed S2MH operations with `--filter
'*MapHeaderBenchmarks.DecodeBorrowedPayload*' --job Short` restored the large
case's 25,667.39 KiB measurement; all four matched the recorded allocations.
Repeat means were 299.521 µs, 7.433 µs, 7.787 µs and 23.212 ms. The initial
allocation difference was not reproduced; its cause has not been established.
These short runs do not establish an allocation or timing regression.

These are preliminary warm-schema measurements, not a speedup or regression
threshold. Wide timing intervals (including ±206.595 µs for the public tournament
case) prevent ranking similar timings. Allocations cover the retained tree and
temporary decoding work, not peak memory or input size. No cold-start, stream or
CLI throughput claim is made. Reports remain ignored under
`artifacts/benchmarks/s15/` and `artifacts/benchmarks/s15-repeat/`.

## S16 localization decoding — 3 December 2026

`LocalizationBenchmarks` measures XML table parsing from in-memory streams,
excluding file I/O, hash checks, header decoding and CLI serialization. The S2ML
case uses the unchanged 10,238-byte `5c64cd37…` localization fixture; S2QL uses
the 417-byte English tournament table `9391ad55…` with three strings. The S2ML
case was run before and after extracting the shared XML reader, under the same
BenchmarkDotNet 0.15.8 ShortRun settings (one launch, three warmups, three measured
iterations), .NET SDK 10.0.403/runtime 10.0.15, Windows 11 and i9-12900K.

| Workload | Before mean | After mean | Before allocation | After allocation |
| --- | ---: | ---: | ---: | ---: |
| Parse S2ML | 46.918 µs | 47.324 µs | 102.79 KiB | 102.79 KiB |
| Parse S2QL | Not implemented | 1.725 µs | Not implemented | 5.58 KiB |

S2ML 99.9% intervals overlap (42.296–51.541 µs before, 43.694–50.953 µs after);
S2QL's interval is wide (0.883–2.566 µs). These preliminary measurements make no
throughput or speed-improvement claim. S2ML allocations are unchanged at reported
precision. Other validation work occurred during the after run. BSN/header parse
paths are unchanged; resolution is opt-in. Reports are ignored under
`artifacts/benchmarks/s16-before` and `artifacts/benchmarks/s16-after`.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks -c Release --no-build -- --filter '*LocalizationBenchmarks*' --job Short --artifacts artifacts/benchmarks/s16-after
```

## S18 lobby attributes

BenchmarkDotNet 0.15.8 ShortRun on Windows 11, i9-12900K, .NET SDK 10.0.405
and runtime 10.0.16. One launch, three warmups and three measurements per
fixture. The table shows ranges across the five Direct Strike summaries.
All workloads parse a complete container with a warm schema and no file I/O.

| Workload | Range of means | Managed allocation per parse |
| --- | ---: | ---: |
| ParseTypedSummary at `ee5399d` | 11.75–12.56 ms | 19.53–19.55 MiB |
| ParseTypedSummary with lazy lobby property | 12.30–14.15 ms | 19.53–19.55 MiB |
| ParseSummaryAndLobbyAttributes | 12.22–18.11 ms | 20.12–20.19 MiB |

Reading the property once adds 0.57–0.64 MiB per summary in these samples.
The getter caches the projection. Timing intervals are wide and overlap,
so these runs cannot establish a reliable throughput difference. Local reports
are under `artifacts/benchmarks/lobby-before` and `lobby-after`. For the baseline
use only the first filter at `ee5399d`.

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks.ParseTypedSummary*' '*StructuralDecodingBenchmarks.ParseSummaryAndLobbyAttributes*' --job Short --artifacts artifacts/benchmarks/lobby-after
```
