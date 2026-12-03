# Sc2GameSummary

Starting point for a standalone C#/.NET library that reads StarCraft II Battle.net
game summaries (`.s2gs`). Created on 3 December 2026 from the Talv discussion,
published format research, and live API/depot checks.

**Status: .NET 10 engineering foundation and five real binary samples.** The
solution contains a library, MSTest tests, and a BenchmarkDotNet runner under
shared quality gates. The library has no parser or public API yet; fixture
verification and parsing follow in the [roadmap](roadmap.md).

## Start here

- [Implementation roadmap](roadmap.md): trackable slices, quality gates, and completion criteria.
- [Scope and boundaries](docs/SCOPE.md): library purpose and research guidance.
- [Binary format notes](docs/FORMAT.md): container, decoder, statistics and pitfalls.
- [API and raw file access](docs/API_ACCESS.md): verified acquisition path and draft differences.
- [Open questions](docs/OPEN_QUESTIONS.md): decisions and evidence still needed.
- [Sources](docs/SOURCES.md): primary references and validation evidence.
- [Samples](samples/README.md): five Direct Strike summaries, two paired replays,
  provenance and validation.
- [Python reference decoder](tools/reference/README.md): pinned offline tooling,
  self-tests and reproducible expected JSON for all five samples.

## Build and validate

Install the .NET 10 SDK selected by `global.json`. From the repository root:

```powershell
dotnet restore Sc2GameSummary.slnx
dotnet build Sc2GameSummary.slnx --configuration Release --no-restore
dotnet format Sc2GameSummary.slnx --verify-no-changes --no-restore
dotnet test Sc2GameSummary.slnx --configuration Release --no-build
```

`Directory.Build.props` applies nullable reference types, .NET analyzers, style
enforcement, and warnings as errors to all three projects. `.editorconfig` defines
the build-enforced C# style. Public library APIs must have XML documentation;
all projects emit documentation files (also required for unused-using enforcement).
The test and benchmark classes have documented, type-scoped `CA1515` exceptions
for MSTest's default discovery and BenchmarkDotNet's generated assembly access.
CI runs the same checks on Windows and Linux, plus a benchmark smoke run.

The initial MSTest smoke test loads the library and checks its target framework,
verifying discovery and the project reference. S02 adds offline fixture validation.

List available benchmarks, then exercise the runner with a short smoke job:

```powershell
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --list flat
dotnet run --project benchmarks/Sc2GameSummary.Benchmarks --configuration Release --no-build -- --filter '*RunnerSmokeBenchmarks*' --job Dry --artifacts artifacts/benchmarks
```

The SHA-256 smoke workload validates generated builds, execution, and allocation
reporting; its timings are not a parser performance baseline. S03 introduces
container benchmarks. Omit `--job Dry` for full measurements. Reports are ignored
under `artifacts/`; the default `BenchmarkDotNet.Artifacts/` directory is also ignored.
Package restore needs NuGet access or a populated package cache; the runtime
library and .NET tests require neither network access nor Python.

## Reference validation

Verify the separate Python reference baseline with Python 3.13.2 (no pip dependencies):

```powershell
python tools/reference/run.py
```

The parser should eventually accept bytes or a stream and return game-summary
data. Network fetching, API authentication, database ingestion and dsstats ratings
belong outside its core. The `src/tools/sc2arcade.v2test` tool in the dsstats repository investigates API
ingestion independently.

These notes distinguish Talv's statements, upstream findings, local observations,
and our proposed design. See the dated evidence before relying on an API detail.

## Repository origin

Copied from the dsstats repository's `src/tools/Sc2GameSummary` folder on
3 December 2026. This repository is independent of dsstats; .NET implementation
starts with the roadmap's engineering foundation slice. The original folder
remains in dsstats as a snapshot.
