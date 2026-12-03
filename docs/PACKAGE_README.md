# Sc2Depot

`Sc2Depot` is the library package of
[Sc2Depot.NET](https://github.com/ipax77/Sc2Depot.NET), providing offline .NET 10
readers for StarCraft II Battle.net depot files. This source build supports game
summaries (`.s2gs`), plain-BSN map headers (`.s2mh`), map information (`.s2mi`),
and caller-supplied localization tables (`.s2ml`). Source builds also decode [S2QH matchmaker headers](docs/MATCHMAKER_HEADERS.md)
with complete raw data and opt-in names/descriptions from caller-supplied `.s2ql` tables.
Maintained by `ipax77`. S2MH, S2MI, S2QH and S2QL support are unreleased and not in the published
`0.1.0-preview.1`; local validation retains that base version until the maintainer
chooses a new release version. These local artifacts must not replace the published package.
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

The summary parser reads one complete ZpmC container using the embedded build-96921
schema. It preserves raw roots, unknown values, original player slots, and all
statistic samples. Resource limits apply independently of optional schema bounds.
Input/data-limit failures throw `InvalidDataException`; invalid arguments throw
argument exceptions. Returned data is independent of the source buffer/stream.

`S2mlStringTable.Parse` reads a bounded XML table from a caller-owned stream.
`summary.Localization.Resolve` uses caller-selected locales and a caller-supplied
table resolver. Missing references retain their indices and remain unresolved.

`MapHeaderParser.Parse` accepts bytes or a caller-owned stream containing one
plain-BSN header. It uses the embedded `Battlenet` catalog and exposes typed
metadata, complete raw values, archive handles and separate locale tables.
ZpmC-wrapped headers are not supported. See [the map-header contract](docs/MAP_HEADERS.md).

`MapInfoParser.Parse` accepts bytes or a caller-owned stream of plain-BSN map
information, using the embedded `Battlenet_Client` catalog. It exposes metadata,
header references, raw clocks and all original bytes. Legacy single-byte suffixes
require explicit opt-in; see [the map-information contract](docs/MAP_INFO.md).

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
