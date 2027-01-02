# Typed summary API (S06–S08, S18)

`GameSummaryParser` is the public, synchronous entry point for one complete S2GS
container. It runs bounded ZpmC inflation, complete structural decoding, and typed
projection using the embedded build-96921 `Battlenet_Client` schema. The runtime
does not read files, contact services, invoke Python, or require an SC2 install.
The API follows the [1.x compatibility policy](COMPATIBILITY.md); see
[release status](RELEASE_READINESS.md) for publication decisions.

```csharp
using Sc2Depot;

byte[] bytes = File.ReadAllBytes("match.s2gs");
GameSummary summary = GameSummaryParser.Parse(bytes);

foreach (SummaryPlayer player in summary.Players)
{
    Console.WriteLine($"Slot {player.Slot}: {player.PlayerObject?.ObjectType?.Name}, " +
        $"role {player.Role?.Name}, result {player.Result?.Name} ({player.Result?.Value})");
}

// Every entry is retained. The caller chooses how to handle multiple/absent primaries.
IEnumerable<SummaryMapEntry> primaryMaps = summary.Map?.Entries
    .Where(entry => entry.Type?.Name == "PRIMARY") ?? [];

using FileStream stream = File.OpenRead("match.s2gs");
GameSummary fromStream = GameSummaryParser.Parse(stream);
// stream remains open; this caller owns and disposes it.
```

## Input, ownership, and failures

`Parse(ReadOnlyMemory<byte>, GameSummaryParseOptions?)` requires exactly one
complete compressed container. A `byte[]` converts to this input type. Keep input
memory unchanged until the call returns; the result retains its own inflated
buffer and is independent of later input mutation. Passing empty memory is a
malformed-input error, including a null array converted to empty memory.

`Parse(Stream, GameSummaryParseOptions?)` reads from the current position through
EOF. It supports non-seekable streams and short reads without querying `Length`
or `Position`. Exactly one container must occupy the remaining stream contents;
trailing data and concatenated containers are rejected. Reading a live stream
that never reaches EOF can block; callers control the source and its timeout.

The parser **always leaves caller streams open**, including on parsing failure,
resource-limit failure, and source I/O failure. It does not rewind or restore the
position. On compressed-size overflow it consumes at most one byte past the
configured limit; it does not drain an oversized stream. No partially parsed
summary is returned. The stream overload buffers compressed data within the byte
limit before inflation; its cost includes that buffer in addition to the owned
inflated data and complete node tree.

| Failure | Exception |
| --- | --- |
| Null stream | `ArgumentNullException` |
| Unreadable stream | `ArgumentException` |
| Invalid limit configuration | `ArgumentOutOfRangeException`, before reading the stream |
| Malformed/unsupported container or BSN, truncated data, exceeded limits, requested schema-bound violation | `InvalidDataException` |
| Source I/O failure | Original source exception, without wrapping |
| Allocation failure with settings unsuitable for the process | Normal runtime allocation exception |

BSN failures include inflated byte offsets; container errors identify their
container context. The format has no root terminator or embedded type ID, so a
valid additional instance-list root is accepted and a cut exactly between
instance roots cannot be identified by BSN alone. See the
[structural contract](BSN_DECODER.md#complete-s2gs-sequence-s05).

## Typed fields and preservation

| View | Data exposed |
| --- | --- |
| `GameSummary.Map` | Variant index, raw speed FourCC, all map entries with ID, packed version, and type |
| `MapNameReference` | Original string-file index and ID, without localization or title guesses |
| `Instance` | Instance ID, server label, and raw server epoch, distinct from lobby advert IDs |
| `SimulationTime`, `EndTime` | Original integers, without duration scaling or DateTime conversion |
| `Players` | Every original summary-player position, object, role, participant result, optional raw race |
| `ResultPlayers` | The separate result-player object list, in its own original order |
| `Statistics` | All definitions, instances, slots, and samples, indexed by namespace/ID; see [statistics contract](STATISTICS.md) |
| `LobbyAttributes` | [Lobby definitions, game-wide and per-slot selections](#lobby-attributes), option codes and text references |
| `Localization` | Original locale/file slots and caller-supplied resolution; see [S08 contract](LOCALIZATION_AND_VIEWS.md) |
| `Roots` | Every complete raw root, including definitions and all result-instance lists |

`Players[slot].Slot` is the original zero-based array position. Empty slots are
included. Computer slots retain their Boolean payload without assigning meaning
to that flag. Human identities expose region, program FourCC, realm, and toon ID.
The attribute `Scope` remains an independent enum value: it never replaces or
renumbers the array position. The result-player list is not joined, filtered,
reordered, padded, or assumed to have the same length as the summary-player list.

A Watcher role has a zero-byte Null child and a null `Result`. It is distinct
from a Participant carrying the result code `WATCHER`. Unknown role and object
tags retain their numeric tag and raw child. Known enum values expose the first
matching schema name; unknown values retain their number with a null name.

Numeric fields use nullable `BigInteger`, preserving unknown and out-of-bounds
values under the default lenient policy, including unsigned 64-bit identifiers.
Null means absent/not applicable, never a fabricated zero. No client defaults
are inferred. Optional absence and a missing field can both yield a null typed
property; their raw nodes distinguish them. Missing lists appear as empty typed
lists, with their absence still visible through the raw root.

`FourCC.Value` is the unsigned big-endian value. `ToString()` preserves all four
bytes as Latin-1 characters, including leading NULs, unknown race codes, and
non-ASCII bytes. No trimming, race guessing, game-data fallback, or speed
conversion occurs. `SimulationTime` is not promised to be elapsed real seconds.
Map versions remain packed integers. Unresolved name references preserve their
original file indices even when external string files are missing.

## Raw access

Map, reference, instance, player, and toon views expose `Raw`, while
`GameSummary.Roots` exposes the full tree.
`SummaryValue` provides its schema name/kind, wire tag, exact inflated offsets,
and original `WireBytes`. It exposes integers/enums, Booleans/raw bytes, byte
sequences, FourCCs, bit counts, floating-point values, choice tags, optional/choice
children, ordered array items, ordered struct fields, and missing field names.
IEEE bit patterns and non-minimal integer encodings remain in `WireBytes`.

`GetField("m_fieldName")` returns null for an absent schema field. An explicitly
absent Optional is a present node with wire tag 4 and null `Child`; a Null-kind
choice payload is a node with tag -1 and an empty byte span. Unknown fields have
their numeric `SummaryField.Tag`, a null `Name`, and a recursively retained value.
Unknown enum values and choice tags remain distinct from missing values.

Returned lists are read-only. Byte memories refer to the summary's owned payload;
callers must not use low-level memory APIs to mutate them. Child/list/field access
creates lightweight wrappers on demand rather than duplicating the full tree.
The typed snapshot and raw data remain usable after the input stream is disposed.
Game-specific player payloads, profile addresses, round lists, and other fields
outside the initial typed view remain available through raw access.

## Lobby attributes

Available in the source build after 1.0.0. The first access to
`summary.LobbyAttributes` creates a read-only view and caches it on that summary.
Enumerate `Definitions` to discover the handles and their local option tables.
Use `Instances` for the actual working-set values. Both lists retain wire order.

For example, the preserved EU Direct Strike sample uses namespace 172033 and ID 3
for its commander choice. Supply the handle for the map and version you are reading.

```csharp
using Sc2Depot;

GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));
LobbyAttributeInstance? attribute = summary.LobbyAttributes.FindInstance(new(172033, 3));
foreach (SummaryPlayer player in summary.Players)
{
    if (player.Role?.Name != "Participant" || player.PlayerObject?.Toon is null)
        continue;

    LobbyAttributeSelection? choice = attribute?.ForPlayer(player);
    if (choice?.Code is FourCC code)
        Console.WriteLine($"Player {player.Slot}, scope {choice.Scope}, code {code.Value:X8}");
}
```

The example filters for human participants. `ForPlayer` itself accepts any role.
Pass a player from the same summary. It indexes a `slot` array by
`player.PlayerObject.Scope.Value` (SLOT1 through SLOT16, encoded as 0–15).
A missing, special or out-of-range scope returns null. Player list position and
result-player order are never used as fallbacks. For a `game` instance, read
`Selections.Single()` directly. Its `Scope` is null and `ForPlayer` returns null.

### Resolving a selection

- The first root holds `m_definitionList` and `m_workingSet.m_instances`.
  Each instance links to a definition by the complete namespace and ID.
  `FindInstance` returns null for missing or repeated instances. A missing,
  incomplete or repeated definition leaves `instance.Definition` null.
  Inspect the ordered lists and `Raw` for all candidates.
- Each selection retains its recorded `Index` and `Baked` flag. `Entry` uses that
  index in the matching definition's `Entries`. An absent, negative or oversized
  index leaves the selection unresolved. No defaults are substituted. Absent or
  unknown data variants have empty `Selections` and retain their raw payloads.
- `Code` preserves the entry's four bytes, including NULs. A missing code or
  unresolved entry yields null. For labels, pass `attribute.Definition?.TextReference`
  or `choice.Entry?.TextReference`, when present, to
  [the S2ML resolver](LOCALIZATION_AND_VIEWS.md#loading-and-resolving-strings).
  No string files are needed to extract codes.

A recorded option can mean `Select` or `Random`. Neither identifies the commander
played. Keep those categories separate from named choices and from missing data.
Map-specific interpretation belongs to the caller. The CLI JSON format is unchanged.

## Limits and compatibility

`GameSummaryParseOptions` is an immutable settings record. Defaults are 16 MiB
each for compressed and inflated input, depth 64, one million cumulative
nodes/missing-field records, one million collection entries, 16 MiB per blob,
and ten bytes per varint. The compressed limit includes the 16-byte header. All
limits apply to both overloads, and the node budget is shared across every root.
The inflated limit is checked before allocating the decompression buffer.

Set `StrictSchemaBounds = true` to additionally check schema numeric/collection
bounds and string validity. Resource limits apply in either mode. Strict bounds
do not establish semantic validity or broaden schema/build support. The library
does not infer schema versions from input; future schema selection remains open.
The option ranges are documented on each property and follow the
[decoder limits](BSN_DECODER.md#schema-bounds-and-resource-limits).

## Evidence and remaining scope

All five preserved fixtures are checked through the public byte/stream API;
typed map entries, identities, scopes, roles/results, raw clocks, and all 16
summary slots are compared with the unchanged structural references. Synthetic
containers cover computer/empty/Watcher/unknown variants, unknown result and
map-entry codes, missing fields, unsigned extremes, raw clocks, and unknown
recursive data. Stream tests cover short reads, current position, EOF, failures,
ownership, compressed limits, and every public decoder-limit setting.

This establishes structural field projection for the current corpus. S08 adds
a real 2019 co-op summary and independent checks of all 128 build events. S09 adds
a real historical melee summary with six Watcher roles and 128 retained events.
Broader historical and game-mode coverage remains limited; see the
[support matrix](SUPPORTED_CASES.md). S07 provides
[statistic association and every raw sample](STATISTICS.md); S08 provides
[caller-supplied localization and richer views](LOCALIZATION_AND_VIEWS.md).
No Direct Strike commander interpretation, inferred display
names, teams inferred from lobby attributes, or semantic JSON export is promised.
