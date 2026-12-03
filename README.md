# Sc2GameSummary

Starting point for a standalone C#/.NET library that reads StarCraft II Battle.net
game summaries (`.s2gs`). Created on 3 December 2026 from the Talv discussion,
published format research, and live API/depot checks.

**Status: documentation, an empty solution, and five real binary samples. No C#
project, parser, or public API has been implemented.** The roadmap starts with a
.NET 10 library, MSTest tests, and a BenchmarkDotNet project under shared quality gates.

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

Verify the Python reference baseline with Python 3.13.2 (no pip dependencies):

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
