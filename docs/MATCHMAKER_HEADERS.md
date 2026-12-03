# Matchmaker-header API (S15–S16, added in 1.0)

Version 1.0 adds offline `.s2qh` decoding through `MatchmakerHeaderParser`,
`MatchmakerHeaderParseOptions`, and `MatchmakerHeader`, with [CLI JSON export](CLI.md).
These additions are not in the published `0.1.0-preview.1` packages.
See [publication status](RELEASE_READINESS.md) and the [compatibility policy](COMPATIBILITY.md).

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
**S2QL**, not S2ML. `SummaryLocalization.Resolve` continues to resolve only S2ML
handles. S16 adds `ResolveS2ql` and `MatchmakerHeader.ResolveStrings` for explicit
caller-supplied S2QL resolution, described below. Parsing a header alone performs
no resolution or I/O.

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
validation, universal build compatibility or live matchmaking behavior.
Tests stay offline and never run Python or regenerate expectations.
See [benchmark measurements](BENCHMARKS.md) for performance scope.

## S2QL string tables and resolution (S16)

`S2qlStringTable.Parse(Stream, int maximumCharacters = 4194304,
int maximumEntries = 65536)` loads an immutable XML table from the current stream
position, through the end of one document. It supports non-seekable short reads,
leaves the stream open on success and failure, and propagates source I/O errors.
It retains decoded strings independently of the stream. Like `S2mlStringTable`,
it exposes `Locale` and `Entries`; it is a text table, not a lossless XML tree.

The supported S2QL dialect is the real fixture form
`<locale locale="enUS"><e id="0">Name</e></locale>` (case-sensitive, no element
namespace). This differs from S2ML's `<Locale region="enUS">`. Other dialects are
not inferred. The optional `locale` attribute is preserved without validation;
absent attributes remain null. Additional attributes (including the observed
`xsi:noNamespaceSchemaLocation`) are ignored and never trigger schema downloads.
IDs are unsigned 32-bit decimal values, exposed as `BigInteger` dictionary keys.
Duplicate IDs, nested entry elements, invalid structure, trailing documents,
DTD declarations and external entities are rejected with `InvalidDataException`.
Comments and processing instructions are ignored. XML entities decode once;
escaped game markup, Unicode, whitespace, CDATA and empty strings remain text.
XML's standard newline normalization applies; no HTML rendering or extra unescape
pass occurs.

The character limit must be positive and includes markup; the entry limit must
be nonnegative. Invalid settings throw `ArgumentOutOfRangeException`, null streams
throw `ArgumentNullException`, and unreadable streams throw `ArgumentException`.
There is no filesystem access, caching or byte-budget policy in the library table
loader; callers may bound input bytes separately.

```csharp
using Sc2Depot;

MatchmakerHeader header = MatchmakerHeaderParser.Parse(File.ReadAllBytes("queue.s2qh"));
Dictionary<string, S2qlStringTable> tables = new(StringComparer.Ordinal);
foreach (string path in Directory.EnumerateFiles("locales", "*.s2ql"))
{
    using FileStream source = File.OpenRead(path);
    tables.Add(Path.GetFileNameWithoutExtension(path), S2qlStringTable.Parse(source));
}

MatchmakerHeaderStrings strings = header.ResolveStrings(
    [new FourCC(0x64654445), new FourCC(0x656E5553)], // deDE, then enUS
    file => tables.GetValueOrDefault(file.Sha256!));
Console.WriteLine(strings.Name?.Text);
Console.WriteLine(strings.Description?.Text);
```

The example's application loads files; the library itself remains offline and
does not validate their hashes. Production callers choose their own loading and
integrity policy. The CLI's stricter file-loading policy is documented in
[CLI.md](CLI.md#s2ql-localization-for-matchmaker-headers-s16).

`ResolveStrings` enumerates the supplied locale order once and resolves `Name`,
`ShortName` and `Description` independently. Each is a `SummaryLocalizedString`
with the unchanged reference, text, original locale and file slot. An absent
reference produces null; an unresolved reference produces a result with null
text/locale/file. An empty string is successfully resolved.

`SummaryLocalization.ResolveS2ql(reference, localeOrder, resolver)` exposes the
same resolution for individual references. It accepts only well-formed 40-byte,
nonzero-hash `s2ql` handles. Other usages, malformed handles and invalid indices
are skipped without invoking the resolver. Missing tables or IDs fall through
to later locales; duplicate locale entries retain wire order. No implicit locale,
slot compaction, hash checking or XML-locale checking occurs; resolver exceptions
propagate. A null reference, order or resolver throws `ArgumentNullException`.
The original S2ML resolver retains its usage restriction and behavior.

Eight [preserved S2QL files](../samples/matchmaker-localization/README.md) cover
English and German for all four S15 headers. Their bytes match the source handles;
every string agrees with independently parsed XML and the pinned text decoder.
This establishes text and reference-link evidence for these files, not a claim
about rendered UI, all S2QL dialects or current queue behavior.
