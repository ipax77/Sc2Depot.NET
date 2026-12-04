# Contributing to Sc2Depot.NET

Development targets .NET 10. Start with the [roadmap](docs/roadmap.md) for completed
work and follow-up areas, the [scope](docs/SCOPE.md) for architectural boundaries,
and [open questions](docs/OPEN_QUESTIONS.md) for unresolved research.

## Repository layout

| Path | Purpose |
| --- | --- |
| `src/Sc2Depot/` | Offline parser and public library APIs |
| `src/Sc2Depot.Cli/` | `sc2depot` command-line JSON exporter |
| `tests/Sc2Depot.Tests/` | MSTest unit and fixture checks |
| `benchmarks/Sc2Depot.Benchmarks/` | BenchmarkDotNet workloads |
| `samples/` | Preserved game data, provenance, and expected results |
| `tools/` | Reference decoders, package smoke checks, and performance tooling |
| `docs/` | API contracts, format research, support limits, and roadmap |

## Making changes

Follow `.editorconfig` and the shared settings in `Directory.Build.props`.
Document public APIs with XML comments and update the relevant API contract when
behavior changes. Keep analyzer exceptions narrow and documented.

Use real fixtures to support compatibility claims and synthetic cases for edge
conditions. Preserve unknown values, original slots, repeated statistics, and raw
clocks. Structural agreement with a reference decoder does not establish a
field's meaning, unit, or label; document the evidence separately.

Run checks appropriate to the change; implementation changes require a clean
Release build and relevant tests. The commands below reproduce the full validation
workflow. For documentation-only changes, check local links and examples against
the implementation. Changes to parsing paths also need benchmark comparisons;
see [measurements and limitations](docs/BENCHMARKS.md).

## Build and validate

Install the .NET 10 SDK selected by `global.json`. From the repository root:

```powershell
dotnet restore Sc2Depot.NET.slnx
dotnet build Sc2Depot.NET.slnx --configuration Release --no-restore
dotnet format Sc2Depot.NET.slnx --verify-no-changes --no-restore
dotnet test Sc2Depot.NET.slnx --configuration Release --no-build
pwsh -NoProfile -File tools/package-smoke/verify.ps1
pwsh -NoProfile -File tools/cli-smoke/verify.ps1
```

`Directory.Build.props` applies nullable reference types, .NET analyzers, style
enforcement, and warnings as errors to all four projects. `.editorconfig` defines
the build-enforced C# style. Public library APIs must have XML documentation;
all projects emit documentation files (also required for unused-using enforcement).
The test and benchmark classes have documented, type-scoped `CA1515` exceptions
for MSTest's default discovery and BenchmarkDotNet's generated assembly access.
The synthetic container test-data helper has a method-scoped `CA5394` exception
for deliberately reproducible pseudo-random bytes; runtime code has no analyzer suppressions.
CI runs the same checks on Windows and Linux, plus a benchmark smoke run.
The package check verifies metadata, licenses, exact archive contents and embedded
resources, restores only the newly built package into a fresh cache, and runs an
ordinary consumer against all seven real summaries. It writes the validated
`.nupkg` under `artifacts/package-smoke/<run>/feed/`; it does not publish.

MSTest loads the library and checks its target framework. The original Direct
Strike fixture harness verifies inventory, input/replay hashes and sizes, saved
API match hashes, and baseline hashes. Its structural checks load all 15 roots
per fixture and compare their types with the reference manifest's contiguous byte
spans and consumption records. These inventory checks validate preserved evidence;
the parser comparisons described below exercise actual S2GS decoding.

The test build copies fixtures into `Fixtures/` beside the test assembly. Loading
uses `AppContext.BaseDirectory`, so no repository discovery or particular working
directory is required. Missing or changed evidence fails the tests; no test
downloads files, invokes Python, or regenerates expectations. See the
[fixture harness](samples/README.md#net-fixture-verification) for details.

Container tests compare the full inflated fixture payloads with independently
recorded Python zlib SHA-256s. Synthetic tests exercise empty payloads, truncated
headers/streams/checksums, invalid zlib data, unsupported versions/dictionaries,
size mismatches, trailing/concatenated streams, and compressed/inflated limits.
See the [container contract](docs/FORMAT.md#container-reader-contract-s03).

BSN tests cover signed-magnitude integers, endian handling, missing fields and
explicit defaults, unknown fields/variants, zero-byte Null choices, malformed
values, and independent schema-bound/resource policies. The pinned schema and
its license are embedded in the library; see [third-party notices](THIRD-PARTY-NOTICES.md).
The schema has no client default values, so unresolved defaults are preserved
explicitly. `S2gsStructuralReader` reads the three required leading roots, then
instance-list roots until end-of-input, using one cumulative decoder budget.
The structural tests compare every decoded value directly with the unchanged
Python JSON, including all 15 root types/spans and exact consumption per original
Direct Strike fixture. The additional co-op and historical fixtures exercise
17-root and 9-root summaries; see the [support matrix](docs/SUPPORTED_CASES.md).
Malformed sequences, incomplete roots, variable root counts, and shared limits
have additional coverage. The library retains raw nodes and bytes without adding
a JSON export API; JSON export is provided by the separate CLI. Public typed-view tests compare
the original five fixtures' map, player, and result fields and exercise synthetic unknown,
empty/computer/observer cases. Byte and stream parsing share limits; tests cover
short reads, current positions, EOF, ownership on failure, and input independence.
Statistic tests compare all 1,380 samples per original Direct Strike fixture and exercise custom
namespaces, missing/duplicate definitions, repeated instances, incomplete keys,
empty slots, and missing/unknown/raw values with synthetic wire fixtures.

## Compatibility review

Follow the [1.x policy](docs/COMPATIBILITY.md). The private development dependency
`Microsoft.CodeAnalysis.PublicApiAnalyzers` checks the library's reviewed
`PublicAPI.Shipped.txt` inventory, including nullable signatures. This file freezes
the 1.0 candidate; its name does not assert publication. Future additions belong
in `PublicAPI.Unshipped.txt` until release review. Inspect overload resolution,
record constructors/deconstruction, defaults and behavior as well as analyzer
results. Do not remove shipped entries or suppress diagnostics to hide a break.

`JsonContractTests` compares complete CLI outputs with checked-in JSON under
`tests/Sc2Depot.Tests/Contracts/`, independent of the current model structure.
It ignores whitespace/object property order but checks properties, scalar kinds
and values, nulls and array order. The same snapshots cover compact and indented
output. Tests never regenerate expected JSON. On failure, they write diagnostic
candidates under the test assembly's ignored `ContractActual/` directory.
Review those diffs explicitly: compatible additive fields require a documented
minor-release decision; breaks require versioning under the policy. Only after
that review should the relevant expected JSON be edited/copied. Never refresh
Python reference evidence as part of this application-contract workflow.

Run the Release build for API checks and the following focused test command:

```powershell
dotnet test tests/Sc2Depot.Tests/Sc2Depot.Tests.csproj -c Release --no-build --filter FullyQualifiedName~JsonContractTests
```

The full validation workflow includes these safeguards on Windows and Linux.

## Benchmarks

List available benchmarks, then exercise the runner with a short smoke job:

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --list flat
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*RunnerSmokeBenchmarks*' --job Dry --artifacts artifacts/benchmarks
```

The SHA-256 smoke workload validates generated builds, execution, and allocation
reporting; its timings are not a parser performance baseline. Container benchmarks
measure header validation and inflation for all five real inputs, excluding file
I/O. Run a short measurement or omit `--job Short` for the default full job:

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s03
```

Measure structural and typed decoding with a warm schema, excluding file I/O:

```powershell
dotnet run --project benchmarks/Sc2Depot.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s08
```

`DecodePayload` measures BSN decoding alone; `InflateAndDecode` also includes the
container reader; `ParseTypedSummary` also constructs public typed views and the
statistics index, parent references, and locale slots. `ParseSummaryAndViews` also
constructs the optional richer views. None of these methods loads S2ML or invokes a resolver. See
[measurements](docs/BENCHMARKS.md) for the results and their
limits. CI executes all benchmarks as Dry smoke jobs. Reports are ignored
under `artifacts/`; the default `BenchmarkDotNet.Artifacts/` directory is also ignored.
Package restore needs NuGet access or a populated package cache; the runtime
library and .NET tests require neither network access nor Python.

## Reference validation

Verify the separate Python reference baseline with Python 3.13.2 (no pip dependencies):

```powershell
python tools/reference/run.py
python -B tools/reference/verify_views.py
python -B tools/reference/verify_release_fixture.py
python -B tools/reference/verify_map_headers.py
python -B tools/reference/verify_map_info.py
python -B tools/reference/verify_matchmaker_headers.py
python -B tools/reference/verify_matchmaker_localization.py
```

These commands are manual development checks, outside automatic CI. Run them
when changing reference tooling, schemas, fixtures, or preserved baselines.
The S08 check verifies
eight real S2ML files and the additional semantic fixtures without network access,
including all 128 real build events against independent sc2reader sources.
The S09 check verifies the historical fixture's complete tree, observers, and
all 128 events, preserving repeated instances lost by the semantic reference.
The S10 check verifies four plain-BSN map headers against the pinned `Battlenet`
catalog, with complete single-root consumption and both byte-exact roundtrips.
Its .NET tests check preserved fixture integrity only; see the
[map-header evidence](samples/map-headers/README.md).
S11 adds separate public decoder tests comparing every S2MH tree node through
both byte/stream overloads with those unchanged baselines, plus boundary cases.
The isolated package consumer also parses all four map headers.
S13 adds four S2MI fixtures and complete public byte/stream comparisons, including
a preserved legacy suffix. The separate S2MI reference check verifies both root
roundtrips with the original suffix appended; see [the evidence](samples/map-info/README.md).
The isolated package consumer exercises all four S2MI files as well.
S15 adds four S2QH fixtures with full byte/stream tree comparisons, both reference
roundtrips, library package consumption and installed CLI export checks. See
[matchmaker-header evidence](samples/matchmaker-headers/README.md).
S16 adds eight hash-linked S2QL tables, checks every string with both ElementTree
and the pinned text decoder, and exercises library resolution and installed CLI
localization export. See [localization evidence](samples/matchmaker-localization/README.md).
The .NET build and test
jobs do not require Python. Normal verification writes only ignored artifacts;
baseline regeneration is an explicit, reviewed reference-tooling operation.

The parser accepts bytes or a stream and returns game-summary data. Network
fetching, API authentication, database ingestion and dsstats ratings
belong outside its core. The `src/tools/sc2arcade.v2test` tool in the dsstats repository investigates API
ingestion independently.

The [source notes](docs/SOURCES.md) distinguish Talv's statements, upstream findings,
local observations, and proposed design. See the dated evidence before relying
on an API detail.

## Repository history and releases

This standalone repository was copied from dsstats's `src/tools/Sc2GameSummary`
folder on 3 December 2026. The original folder remains there as a snapshot.
Research context and source attribution live in [Sources](docs/SOURCES.md);
implementation milestones and their validation evidence live in the
[roadmap](docs/roadmap.md).

The prepared package version is `1.0.0`; the previously published preview is
`0.1.0-preview.1`. Packaging and smoke checks do not publish packages. Follow
the [release policy](docs/RELEASE_READINESS.md) for a release; publication is a
separate manual decision.
