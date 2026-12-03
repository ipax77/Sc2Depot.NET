# Matchmaker-header API (S15, unreleased)

Source builds expose offline `.s2qh` decoding through `MatchmakerHeaderParser`,
`MatchmakerHeaderParseOptions`, and `MatchmakerHeader`, with [CLI JSON export](CLI.md).
These additions are not in the published `0.1.0-preview.1` packages.

```csharp
using Sc2Depot;

MatchmakerHeader header = MatchmakerHeaderParser.Parse(File.ReadAllBytes("queue.s2qh"));
Console.WriteLine($"Queue {header.Id}, raw version {header.Version}: {header.Maps.Count} maps");
using FileStream stream = File.OpenRead("queue.s2qh");
MatchmakerHeader streamed = MatchmakerHeaderParser.Parse(stream); // Leaves stream open.
```

## Input and ownership

`Parse(ReadOnlyMemory<byte>, MatchmakerHeaderParseOptions? = null)` and
`Parse(Stream, MatchmakerHeaderParseOptions? = null)` decode exactly one plain-BSN
`Battlenet::MatchMaker::Header` using the embedded build-96921 **Battlenet_Client**
catalog. No decompression, schema selection, network or filesystem access occurs.
Every trailing byte is rejected, including a second root. The S2MI legacy-suffix
option does not apply to S2QH.

The byte overload checks its limit before copying and owns the accepted bytes.
The stream overload reads from the current position through EOF without seeking,
supports short reads, and retains its own buffer. Neither success nor failure
closes or rewinds the caller's stream. A size failure reads at most one excess byte.
Returned memory views must not be modified through low-level APIs.

Malformed/truncated input, incompatible wire types, ZpmC containers, exhausted
budgets and trailing data throw `InvalidDataException`. Invalid limit settings
throw `ArgumentOutOfRangeException`; null/unreadable streams throw argument
exceptions. Source `IOException` instances propagate unchanged.
BSN structs carry no type identifier: sparse or structurally compatible unrelated
structs cannot always be distinguished from a matchmaker header. Missing fields
remain missing, even with strict schema bounds enabled.

## Limits

The immutable options record uses the same independent resource budgets as the
other plain-BSN readers:

| Setting | Default | Valid range / meaning |
| --- | ---: | --- |
| `MaxInputBytes` | 16 MiB | Nonnegative; entire input |
| `MaxDepth` | 64 | 0–128; root depth is zero |
| `MaxNodes` | 1,000,000 | Positive; includes missing-field records |
| `MaxCollectionLength` | 1,000,000 | Nonnegative; includes absent fields |
| `MaxBlobBytes` | 16 MiB | Nonnegative; per blob/string/bit-array storage |
| `MaxVarintBytes` | 10 | 1–128; encoded integer length |
| `StrictSchemaBounds` | false | Optional pinned bounds and string validity |

See the shared [BSN contract](BSN_DECODER.md).

## Metadata and raw fidelity

`Region`, `Id`, `Version`, `TeamSize`, `TeamCount`, `ComputerTeamCount` and
`UiSortOrder` retain nullable `BigInteger` values. No integer is narrowed, region
label assigned, or version interpreted as a client build. `ProgramId` and
`PremadeTeamsAttribute` preserve all four bytes, including NULs and unknown codes.
`IsActive`, `CountsTowardPopularity` and `AllowsArrangedTeams` are stored flags,
not checks of current service state.

`NameReference`, `ShortNameReference` and `DescriptionReference` preserve unresolved
file indices and string IDs. `Localization` retains every locale/file slot,
including duplicates, malformed handles and zero hashes. Real fixtures reference
**S2QL**, not S2ML: the reused `SummaryLocalization.Resolve` method only resolves
S2ML handles and leaves S2QL references unresolved without invoking its resolver.
S2QL loading or title resolution is outside this slice.

`Maps` retains every complete map entry, its map link and attribute deltas in
original order; no map is fetched or deduplicated. `Tags`, `DefinitionHandles`
and `VisualFiles` likewise preserve ordered raw values and duplicates.
`TournamentConfiguration` retains its complete structure;
`AlliedCommanderSettings` exposes the optional child, or null when unset/missing.
The presence of commander settings does not identify a player's commander.

`Raw` retains the full root, all other configuration (including optimizer and
floating-point fields), unknown tags, missing-field records, and original wire
bytes. `ConsumedBytes` equals the input length. Raw offsets are relative to the
plain file. Exact IEEE floating-point bits remain in `WireBytes`. Absent lists
appear empty in projections while their absence remains distinguishable in `Raw`.

## Evidence and limits

Four unchanged [cache fixtures](../samples/matchmaker-headers/README.md) cover
1, 9, 15 and 180 map entries, commander settings and enabled tournament settings.
Both public input paths are compared against every node of pinned Python output,
including floats, with fixture/baseline hashes and complete consumption checked.
Synthetic tests cover unknown/missing data, repeated lists, raw numeric extremes,
S2QL slots, all resource limits, malformed/trailing data and stream failures.

This establishes structural agreement for those inputs, not independent semantic
validation, universal build compatibility, live matchmaking behavior or S2QL
support. Tests stay offline and never run Python or regenerate expectations.
See [benchmark measurements](BENCHMARKS.md) for performance scope.
