# Sc2Depot.NET

Offline .NET readers for StarCraft II Battle.net depot files. Version 1.0 supports
game summaries (`.s2gs`), plain-BSN map headers (`.s2mh`), map information (`.s2mi`),
matchmaker headers (`.s2qh`), and caller-supplied localization (`.s2ml`/`.s2ql`).
Extract map, player, result, and score-screen data, explore statistics and build
orders, or export a summary to JSON.

Version 1.0.0 is available on NuGet for .NET 10. Use
[`Sc2Depot`](https://www.nuget.org/packages/Sc2Depot/1.0.0) in your application or install
[`Sc2Depot.Cli`](https://www.nuget.org/packages/Sc2Depot.Cli/1.0.0) for the `sc2depot` command.
Both packages follow the [1.x compatibility policy](docs/COMPATIBILITY.md).

Parsing works offline, with no StarCraft II installation, Python, service access,
or third-party runtime NuGet dependencies.

## Features

- Typed map, player, and result data, with original player slots and raw clocks.
- Statistics indexed by namespace and ID, preserving repeated definitions,
  instances, and every sample.
- Optional score groups, graph selections, and build-order views.
- Localization through caller-supplied S2ML string tables and explicit fallback.
- Complete decoded raw data alongside typed views, including readable unknown fields.
- Bounded decompression and decoding, with configurable resource limits.
- A separate `sc2depot` CLI for JSON export, including optional raw data.

The [1.1.0 source build](CHANGELOG.md) adds
[`summary.LobbyAttributes`](docs/TYPED_SUMMARIES.md#lobby-attributes) for game-wide
settings and per-player choices with their original codes and optional label
references. The NuGet examples below use the published 1.0.0 packages.

## Quick start

The examples below require the .NET 10 SDK. For building from source, see
[CONTRIBUTING.md](CONTRIBUTING.md#build-and-validate).

### Export a summary to JSON

Install the CLI from NuGet, then run it against your own `.s2gs` file.

```powershell
dotnet tool install --global Sc2Depot.Cli --version 1.0.0
sc2depot match.s2gs > match.json
```

If you have checked out this repository, you can also try a Direct Strike sample
from the repository root:

```powershell
sc2depot samples/f832a479883421a26422d27535e4ee726bbefd04315f43f47af34038336cff85.s2gs
```

Add `--raw` before the filename to include the full decoded tree. JSON goes to
standard output and diagnostics to standard error. See the [CLI guide](docs/CLI.md)
for options, output conventions, and source-build instructions.

The CLI also exports map headers, map information, and matchmaker headers.
It selects the decoder by file extension, ignoring case.

```powershell
sc2depot map.s2mh > map.json
sc2depot map.s2mi > info.json
sc2depot queue.s2qh > queue.json
```

For renamed files or binary stdin, use `--format` with `s2gs`, `s2mh`, `s2mi`, or
`s2qh`. Bare `-` defaults to S2GS. Legacy S2MI files with a single trailing byte
require `--allow-legacy-trailing-byte`. The CLI retains that byte in JSON.

### Use the library

From your .NET 10 application's project directory, add the library from NuGet:

```powershell
dotnet add package Sc2Depot --version 1.0.0
```

Parse a file and inspect its player slots:

```csharp
using Sc2Depot;

GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));
foreach (SummaryPlayer player in summary.Players)
{
    Console.WriteLine($"Slot {player.Slot}: {player.PlayerObject?.ObjectType?.Name}, {player.Result?.Name}");
}

using FileStream stream = File.OpenRead("match.s2gs");
GameSummary fromStream = GameSummaryParser.Parse(stream); // Leaves stream open.
```

`summary.Statistics` exposes definitions, instances, and a namespace/ID lookup.
`summary.Statistics.CreateViews()` adds score groups, graph selections, and build
orders. `summary.Localization` resolves references through string tables you load.
See the [typed API](docs/TYPED_SUMMARIES.md), [statistics](docs/STATISTICS.md), and
[localization and views](docs/LOCALIZATION_AND_VIEWS.md) guides for examples and contracts.

## Supported data and limits

Parse plain-BSN map headers (`.s2mh`) with
`MapHeaderParser.Parse(File.ReadAllBytes("map.s2mh"))`. The result exposes map
metadata, archive references, variant/dependency lists and the complete raw tree.
Four preserved map headers validate this reader; see the [API contract](docs/MAP_HEADERS.md).
`MapInfoParser.Parse` decodes `.s2mi` map information,
including typed metadata, header references and complete raw data. Four preserved
fixtures validate this reader; see the [API and legacy-suffix policy](docs/MAP_INFO.md).
`MatchmakerHeaderParser.Parse` decodes `.s2qh` queue metadata and raw configuration;
`ResolveStrings` uses caller-supplied `.s2ql` tables. Four preserved headers and
eight localization tables validate these paths; see the [contract](docs/MATCHMAKER_HEADERS.md).

Validation includes seven real summaries: five Direct Strike games, a 2019 co-op
game, and a 2012 melee/observer game, plus synthetic edge cases. The parser uses an
embedded build-96921 BSN schema; it does not automatically select schemas or
guarantee compatibility with every historical or future game build.

Player names and Direct Strike commanders are not inferred. Raw clocks are not
converted to wall-clock time, and localization files are not downloaded. Replay
parsing, network fetching, authentication, and database integration belong outside
this library. See the [support matrix](docs/SUPPORTED_CASES.md) for verified cases
and interpretation limits, and [API access notes](docs/API_ACCESS.md) for acquiring
summary files separately.

## Documentation

- [Changelog](CHANGELOG.md), [1.x compatibility policy](docs/COMPATIBILITY.md) and [release status](docs/RELEASE_READINESS.md)
- [CLI usage and JSON export](docs/CLI.md)
- [Typed summary API](docs/TYPED_SUMMARIES.md)
- [Statistics API](docs/STATISTICS.md)
- [Localization, score groups, graphs, and build orders](docs/LOCALIZATION_AND_VIEWS.md)
- [Binary format](docs/FORMAT.md) and [BSN decoder](docs/BSN_DECODER.md)
- [Sample files and provenance](samples/README.md)
- [Benchmarks](docs/BENCHMARKS.md)
- [Roadmap](docs/roadmap.md), [scope](docs/SCOPE.md), and [open questions](docs/OPEN_QUESTIONS.md)
- [Research sources and acknowledgements](docs/SOURCES.md)

## Contributing

The source is on GitHub at [ipax77/Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET).
See [CONTRIBUTING.md](CONTRIBUTING.md) for the repository layout, build and test
commands, reference validation, and benchmarking. [AGENTS.md](AGENTS.md) provides
repository guidance for coding agents. CI is configured to build, test, and verify
packages on Windows and Linux. Python reference verification is available as a
manual development check.

## License

Project code is licensed under the [MIT License](LICENSE). See
[third-party notices](THIRD-PARTY-NOTICES.md) for the embedded schema, reference
tooling, and sample provenance; third-party game data has separate rights.
