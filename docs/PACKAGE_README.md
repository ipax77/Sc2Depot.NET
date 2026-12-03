# Sc2Depot

`Sc2Depot` is the library package of
[Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET), providing offline .NET 10
readers for StarCraft II Battle.net depot files. This preview supports game
summaries (`.s2gs`) and caller-supplied localization tables (`.s2ml`);
map headers/information and matchmaker headers are future extensions.
This is preview `0.1.0-preview.1`, maintained by `ipax77`.
It has no third-party runtime package dependencies and does not require Python,
network access, credentials, or an installed game.

```csharp
using Sc2Depot;

GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));
foreach (SummaryPlayer player in summary.Players)
{
    Console.WriteLine($"Slot {player.Slot}: {player.Result?.Name}");
}

using FileStream stream = File.OpenRead("match.s2gs");
GameSummary streamed = GameSummaryParser.Parse(stream); // Leaves stream open.
SummaryStatisticViews views = streamed.Statistics.CreateViews();
foreach (SummaryBuildOrder build in views.BuildOrders)
{
    foreach (SummaryBuildOrderEntry entry in build.OrderedEntries)
    {
        Console.WriteLine($"Slot {build.Slot}, game second {entry.WholeGameSeconds}: {entry.Statistic.Key}");
    }
}
```

The parser reads one complete ZpmC container using the embedded build-96921
schema. It preserves raw roots, unknown values, original player slots, and all
statistic samples. Resource limits apply independently of optional schema bounds.
Input/data-limit failures throw `InvalidDataException`; invalid arguments throw
argument exceptions. Returned data is independent of the source buffer/stream.

`S2mlStringTable.Parse` reads a bounded XML table from a caller-owned stream.
`summary.Localization.Resolve` uses caller-selected locales and a caller-supplied
table resolver. Missing references retain their indices and remain unresolved.

The preview targets the verified cases described in `docs/SUPPORTED_CASES.md`.
S2GS has no known replay-style game-build identifier for automatic schema selection.
The parser uses schema 96921 for every input; historical/future build compatibility
is limited to verified evidence. See the [schema compatibility limitations](docs/SUPPORTED_CASES.md#bsn-schema-compatibility).
It does not promise universal historical schema support, replay reconstruction,
wall-clock scaling, Direct Strike commander inference, or automatic label fetching.
Breaking API/behavior changes may occur in later previews and will be documented.
The full contracts and release policy are included under `docs/` in this package.
References within those documents to source files, fixtures, and benchmark
reports describe repository evidence; those development artifacts are not packaged.

Licensed under MIT; see `LICENSE`, `THIRD-PARTY-NOTICES.md`, and
`licenses/LICENSE-MIT`. Game-data fixtures and Python reference tools are
not included in this package.
