# Sc2Depot.NET

Offline .NET readers for StarCraft II Battle.net depot files. The current preview
parses game summaries (`.s2gs`) and caller-supplied localization tables (`.s2ml`).
Extract map, player, result, and score-screen data, explore statistics and build
orders, or export a summary to JSON.

The library package and namespace are `Sc2Depot`; the tool package is
`Sc2Depot.Cli`, providing the `sc2depot` command.
Source: [ipax77/Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET).

Parsing works offline, with no StarCraft II installation, Python, service access,
or third-party runtime NuGet dependencies.

**Preview:** targets .NET 10; current local package version is
`0.1.0-preview.1`. The API may change during preview. Build from source using the
instructions below; see the [release policy](docs/RELEASE_READINESS.md) for package
publication status.

## Features

- Typed map, player, and result data, with original player slots and raw clocks.
- Statistics indexed by namespace and ID, preserving repeated definitions,
  instances, and every sample.
- Optional score groups, graph selections, and build-order views.
- Localization through caller-supplied S2ML string tables and explicit fallback.
- Complete decoded raw data alongside typed views, including readable unknown fields.
- Bounded decompression and decoding, with configurable resource limits.
- A separate `sc2depot` CLI for JSON export, including optional raw data.

## Quick start

Install the .NET 10 SDK selected by [global.json](global.json), then run these
commands from the repository root:

```powershell
dotnet restore Sc2Depot.NET.slnx
dotnet build Sc2Depot.NET.slnx --configuration Release --no-restore
```

### Export a summary to JSON

Run the CLI against your own `.s2gs` file:

```powershell
dotnet run --project src/Sc2Depot.Cli --configuration Release --no-build -- match.s2gs
```

To try it immediately with a checked-in Direct Strike sample:

```powershell
dotnet run --project src/Sc2Depot.Cli --configuration Release --no-build -- samples/f832a479883421a26422d27535e4ee726bbefd04315f43f47af34038336cff85.s2gs
```

Add `--raw` before the filename to include the full decoded tree. JSON goes to
standard output and diagnostics to standard error. See the [CLI guide](docs/CLI.md)
for options, output conventions, and local tool packaging and installation.

### Use the library

Reference `src/Sc2Depot/Sc2Depot.csproj` from a .NET 10 application:

```powershell
dotnet add path/to/YourApp.csproj reference src/Sc2Depot/Sc2Depot.csproj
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

Map headers (`.s2mh`), map information (`.s2mi`), and matchmaker headers (`.s2qh`)
are potential extensions, not implemented formats. See the [scope](docs/SCOPE.md)
for the intended direction.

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

See [CONTRIBUTING.md](CONTRIBUTING.md) for the repository layout, build and test
commands, reference validation, and benchmarking. [AGENTS.md](AGENTS.md) provides
repository guidance for coding agents. CI is configured to build, test, and verify
packages on Windows and Linux. Python reference verification is available as a
manual development check.

## License

Project code is licensed under the [MIT License](LICENSE). See
[third-party notices](THIRD-PARTY-NOTICES.md) for the embedded schema, reference
tooling, and sample provenance; third-party game data has separate rights.
