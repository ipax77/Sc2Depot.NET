# Sc2GameSummary

Starting point for a standalone C#/.NET library that reads StarCraft II Battle.net
game summaries (`.s2gs`). Created on 3 December 2026 from the Talv discussion,
published format research, and live API/depot checks.

**Status: S09 release readiness; local preview package `0.1.0-preview.1`.** The
solution contains a library, a packagable CLI, MSTest tests, and a BenchmarkDotNet runner under
shared quality gates. MSTest verifies five Direct Strike inputs, a real co-op
build-order fixture, and a historical melee/observer fixture against their saved
structural baselines. An internal container reader validates headers, inflates
bounded payloads, and rejects incomplete or trailing compressed data. The BSN
decoder reads the full root sequence using the embedded pinned schema. Every
serialized value, root boundary, and consumed byte count matches the saved
structural references. Typed views preserve original slots, raw clocks, and
unknown values; complete raw roots remain accessible. Statistics associate all
definitions and samples by namespace/ID without losing unknown definitions or
empty value slots. S08 adds bounded S2ML loading, explicit locale fallback, score
groups, graphs, and build-order projections. All 128 events in a preserved real
co-op summary agree with an independent decoder and build-order implementation.
S09 adds verified package contents and a consumer restored from a fresh local feed.
The historical fixture checks six real observers and all 128 build events,
including repeated instances that the upstream semantic view drops.
Publication requires a separate manual decision; see the [roadmap](roadmap.md)
and [release policy and review](docs/RELEASE_READINESS.md).

## Start here

- [Implementation roadmap](roadmap.md): trackable slices, quality gates, and completion criteria.
- [Scope and boundaries](docs/SCOPE.md): library purpose and research guidance.
- [Binary format notes](docs/FORMAT.md): container, decoder, statistics and pitfalls.
- [BSN decoder contract](docs/BSN_DECODER.md): values, defaults, schema selection, and limits.
- [Typed summary API](docs/TYPED_SUMMARIES.md): usage, models, raw access, errors, and stream ownership.
- [Command-line tool](docs/CLI.md): package/install `Sc2GameSummary.Cli` and export summaries with `sc2gs`.
- [Statistics API](docs/STATISTICS.md): namespace/ID associations, duplicate keys, slots, and complete raw samples.
- [Localization and richer views](docs/LOCALIZATION_AND_VIEWS.md): S2ML resolution, groups, graphs, build orders, and evidence limits.
- [Preview support matrix](docs/SUPPORTED_CASES.md): verified cases and explicit limits.
- [Release readiness](docs/RELEASE_READINESS.md): package identity, API/performance review, validation, and publication policy.
- [API and raw file access](docs/API_ACCESS.md): verified acquisition path and draft differences.
- [Open questions](docs/OPEN_QUESTIONS.md): decisions and evidence still needed.
- [Sources](docs/SOURCES.md): primary references and validation evidence.
- [Samples](samples/README.md): five Direct Strike summaries, co-op and historical observer summaries, two paired replays,
  provenance and validation.
- [Python reference decoder](tools/reference/README.md): pinned offline tooling,
  self-tests and reproducible expected JSON for all five samples.

## Parse a summary

```csharp
using Sc2GameSummary;

GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));
foreach (SummaryPlayer player in summary.Players)
{
    Console.WriteLine($"Slot {player.Slot}: {player.PlayerObject?.ObjectType?.Name}, {player.Result?.Name}");
}

using FileStream stream = File.OpenRead("match.s2gs");
GameSummary fromStream = GameSummaryParser.Parse(stream); // Leaves stream open.
```

The parser reads one complete ZpmC container using the embedded schema. It keeps
empty/computer/observer slots, unknown numeric values, and raw timestamps.
`GameSummaryParseOptions` configures bounded resource use and optional schema
bounds. See the [API contract](docs/TYPED_SUMMARIES.md) before interpreting clock
units or handling missing fields and unknown values.

`summary.Statistics.Definitions` and `.Instances` retain their source ordering.
`.ByKey[new StatisticKey(namespaceNumber, statisticId)]` returns all matching
definitions and instances, including repeated keys. Each instance retains every
player-value slot and sample; an unknown definition never discards data. See the
[statistics contract](docs/STATISTICS.md) for positional associations and raw clocks.

`summary.Localization` preserves locale/file indices and resolves references using
caller-loaded `S2mlStringTable` objects. `summary.Statistics.CreateViews()` creates
optional score groups, graph selections, and build orders while retaining original
samples. See [usage and contracts](docs/LOCALIZATION_AND_VIEWS.md).

## Build and validate

Install the .NET 10 SDK selected by `global.json`. From the repository root:

```powershell
dotnet restore Sc2GameSummary.slnx
dotnet build Sc2GameSummary.slnx --configuration Release --no-restore
dotnet format Sc2GameSummary.slnx --verify-no-changes --no-restore
dotnet test Sc2GameSummary.slnx --configuration Release --no-build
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

MSTest loads the library and checks its target framework, then verifies fixture
inventory, input/replay hashes and sizes, saved API match hashes, and all ten
baseline hashes. Structural checks load all 15 roots per fixture and compare
their types with the reference manifest's contiguous byte spans and consumption
records. These fixture checks validate preserved evidence; they do not decode
S2GS bytes or independently establish the recorded roundtrips or semantic interpretations.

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
Python JSON, including all 15 root types/spans and exact consumption per fixture.
Malformed sequences, incomplete roots, variable root counts, and shared limits
have additional coverage. The library retains raw nodes and bytes without adding
a JSON export API; JSON export is provided by the separate CLI. Public typed-view tests compare
all five fixtures' map, player, and result fields and exercise synthetic unknown,
empty/computer/observer cases. Byte and stream parsing share limits; tests cover
short reads, current positions, EOF, ownership on failure, and input independence.
Statistic tests compare all 1,380 samples per real fixture and exercise custom
namespaces, missing/duplicate definitions, repeated instances, incomplete keys,
empty slots, and missing/unknown/raw values with synthetic wire fixtures.

List available benchmarks, then exercise the runner with a short smoke job:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --list flat
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*RunnerSmokeBenchmarks*' --job Dry --artifacts artifacts/benchmarks
```

The SHA-256 smoke workload validates generated builds, execution, and allocation
reporting; its timings are not a parser performance baseline. Container benchmarks
measure header validation and inflation for all five real inputs, excluding file
I/O. Run a short measurement or omit `--job Short` for the default full job:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*ContainerBenchmarks*' --job Short --artifacts artifacts/benchmarks/s03
```

Measure structural and typed decoding with a warm schema, excluding file I/O:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*StructuralDecodingBenchmarks*' --job Short --artifacts artifacts/benchmarks/s08
```

`DecodePayload` measures BSN decoding alone; `InflateAndDecode` also includes the
container reader; `ParseTypedSummary` also constructs public typed views and the
statistics index, parent references, and locale slots. `ParseSummaryAndViews` also
constructs the optional richer views. Neither method loads S2ML or invokes a resolver. See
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
```

CI runs these commands in a separate Python reference job. The S08 check verifies
eight real S2ML files and the additional semantic fixtures without network access,
including all 128 real build events against independent sc2reader sources.
The S09 check verifies the historical fixture's complete tree, observers, and
all 128 events, preserving repeated instances lost by the semantic reference.
The .NET build and test
jobs do not require Python. Normal verification writes only ignored artifacts;
baseline regeneration is an explicit, reviewed reference-tooling operation.

The parser accepts bytes or a stream and returns game-summary data. Network
fetching, API authentication, database ingestion and dsstats ratings
belong outside its core. The `src/tools/sc2arcade.v2test` tool in the dsstats repository investigates API
ingestion independently.

These notes distinguish Talv's statements, upstream findings, local observations,
and our proposed design. See the dated evidence before relying on an API detail.

## Repository origin

Copied from the dsstats repository's `src/tools/Sc2GameSummary` folder on
3 December 2026. This repository is independent of dsstats; .NET implementation
starts with the roadmap's engineering foundation slice. The original folder
remains in dsstats as a snapshot.
