# Sc2GameSummary

Starting point for a standalone C#/.NET library that reads StarCraft II Battle.net
game summaries (`.s2gs`). Created on 3 December 2026 from the Talv discussion,
published format research, and live API/depot checks.

**Status: documentation, buildable .NET 10 project scaffold, and five real binary
samples. No parser or public API has been implemented.** The project has no package
dependencies and is not yet packable or included in the server solution.

## Start here

- [Scope and implementation plan](docs/SCOPE.md): proposed boundaries and priorities.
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

Build the scaffold from the repository root:

```powershell
dotnet build Sc2GameSummary.csproj
```

The parser should eventually accept bytes or a stream and return game-summary
data. Network fetching, API authentication, database ingestion and dsstats ratings
belong outside its core. The `src/tools/sc2arcade.v2test` tool in the dsstats repository investigates API
ingestion independently.

These notes distinguish Talv's statements, upstream findings, local observations,
and our proposed design. See the dated evidence before relying on an API detail.

## Repository origin

Copied from the dsstats repository's `src/tools/Sc2GameSummary` folder on
3 December 2026. This repository builds independently; dsstats is not required.
The original folder remains in dsstats as a snapshot.
