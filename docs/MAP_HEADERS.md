# Map-header API (S11, unreleased)

Source builds expose an offline S2MH reader. This API is not included in the
published `0.1.0-preview.1` packages; a new release version and publication remain
separate decisions. S12 source builds also provide [CLI JSON export](CLI.md),
selecting S2MH automatically from the input file's extension.

```csharp
using Sc2Depot;

using FileStream source = File.OpenRead("map.s2mh");
MapHeader header = MapHeaderParser.Parse(source); // Leaves source open.
Console.WriteLine($"Map {header.Id}, raw version {header.Version}: {header.FileName}");
Console.WriteLine($"Archive hash: {header.ArchiveHandle?.Sha256}");
foreach (SummaryValue variant in header.Variants)
{
    Console.WriteLine(variant.GetField("m_variantId")?.GetField("m_mode")?.Number);
}

MapHeader fromBytes = MapHeaderParser.Parse(File.ReadAllBytes("map.s2mh"),
    new MapHeaderParseOptions { MaxInputBytes = 1024 * 1024 });
```

## Input, schema and ownership

`MapHeaderParser.Parse(ReadOnlyMemory<byte>, MapHeaderParseOptions? = null)` and
`Parse(Stream, MapHeaderParseOptions? = null)` accept exactly one **plain-BSN**
`Battlenet::S2Map::Header` root. They explicitly select the embedded build-96921
**`Battlenet`** catalog, resolving the root by name. S2GS uses `Battlenet_Client`;
its root sequence and container rules are not reused for S2MH.

All four real fixtures are plain BSN. ZpmC-wrapped inputs, empty/truncated files,
wrong root wire types, extra roots and trailing bytes are rejected. There is no
automatic format detection, decompression or game-build selection. Because BSN
structs have no independent type identifier, a structurally compatible unrelated
struct cannot always be distinguished from a sparse header. Missing fields are
preserved, not treated as proof of corruption or replaced with guessed defaults.

The byte overload checks the size budget before copying. The result owns its
bytes, independently of later caller-buffer mutations. The stream overload reads
from the current position through EOF without seeking, handles short reads, and
retains a private buffer. It never closes the caller's stream, including on
failure, and never restores its position. An oversized stream is read at most one
byte past `MaxInputBytes`; synchronous source reads can block on caller I/O.
`ConsumedBytes` equals the complete accepted file length. Raw offsets are relative
to that plain file, and `Raw.WireBytes` retains it in full. Returned memory views
must not be modified through low-level APIs.

Malformed input, unsupported wire data, trailing content and exhausted budgets
throw `InvalidDataException`. Invalid limit values throw `ArgumentOutOfRangeException`;
null/unreadable streams throw argument exceptions. Source `IOException` instances
propagate unchanged. The parser does not perform file, network, cache or resolver I/O.

## Limits

`MapHeaderParseOptions` is an immutable record. Defaults match the existing BSN
decoder budgets; schema-bound checks are optional and resource checks are mandatory.

| Setting | Default | Valid range / meaning |
| --- | ---: | --- |
| `MaxInputBytes` | 16 MiB | Nonnegative; entire plain-BSN file |
| `MaxDepth` | 64 | 0–128; root depth is zero |
| `MaxNodes` | 1,000,000 | Positive; includes missing-field records |
| `MaxCollectionLength` | 1,000,000 | Nonnegative; array/struct sizes, including absent fields |
| `MaxBlobBytes` | 16 MiB | Nonnegative; per blob/string/bit-array storage |
| `MaxVarintBytes` | 10 | 1–128; encoded integer length |
| `StrictSchemaBounds` | false | Enforces pinned bounds and string validity; does not establish semantic validity |

See the shared [BSN contract](BSN_DECODER.md) for wire validation and unknown-value
behavior. Unknown zero-payload choices remain subject to the same limitations.

## Result and preservation

`MapHeader` exposes nullable `BigInteger` metadata: `Id`, raw packed `Version`,
`MapNamespace`, `Width`, `Height`, and `DefaultVariantIndex`. No values are narrowed,
no dimension units are assigned, and the default index is not clamped to the
variant list. A map version is not a client-build identifier.

`FileName` is the embedded filename, not a localized display title or a safe local
path. It retains valid UTF-8 exactly, including empty strings and NULs. In lenient
mode invalid UTF-8 yields null while `FileNameBytes` retains every byte. Strict
schema mode rejects invalid UTF-8. Missing filename and invalid text remain
distinguishable through `FileNameBytes` and the raw node.

`ArchiveHandle` is a `DepotCacheHandle` with the original `Raw` node and `Bytes`.
Exactly 40 bytes expose untrimmed `Usage`/`Region` FourCCs, a lowercase `Sha256`,
and `IsZero` for an all-zero hash. Unknown codes are preserved. Malformed lengths
remain available but have null decoded properties and `IsZero == false`.

`Variants`, `Dependencies`, `AttributeDefinitions`, and `ResultDefinitions` expose
ordered, read-only lists of complete `SummaryValue` structures. Duplicates and
unknown fields survive. Missing lists appear empty, with absence still recorded
in `Raw`. `WorkingSet` retains its complete structure. `Raw` contains every root
field, including arcade data, permissions, visuals, `m_game`, and future readable
fields; no schema section is discarded. `GetField`, `Fields`, `Items`, `Child`,
`Number`, `Bytes`, enums, variants, and `MissingFields` expose these values.

The existing `SummaryValue`, `SummaryStringReference` and `SummaryLocalization`
names are retained for source compatibility; they also represent the same BSN
structures in map headers. No summary statistics or build-order semantics are
inferred from a header's result definitions.

## Caller-supplied localization

`Localization` represents `m_bnet.m_locales`; `WorkingSetLocalization` represents
`m_bnet.m_workingSet.m_locales`. They remain separate and preserve duplicate locales
and every original file slot, including zero and malformed references.
`NameReference` and `DescriptionReference` come from the working set. Resolve
those explicitly through `WorkingSetLocalization`:

```csharp
SummaryStringReference? name = header.NameReference;
if (name is not null)
{
    // The caller supplies and hash-verifies these tables; the library fetches nothing.
    Dictionary<string, S2mlStringTable> tablesByHash = [];
    SummaryLocalizedString title = header.WorkingSetLocalization.Resolve(
        name, [new FourCC(0x656E5553)], // enUS
        file => tablesByHash.GetValueOrDefault(file.Sha256!));
    Console.WriteLine(title.Text); // Null when no supplied table resolves the reference.
}
```

The existing [localization contract](LOCALIZATION_AND_VIEWS.md) defines fallback,
unresolved results and resolver exception propagation. No locale is selected
implicitly, and no tables are merged or downloaded.

## Evidence and limits

All four unchanged [S10 fixtures](../samples/map-headers/README.md) are compared
through both public input overloads against every node of their preserved Python
structural trees, including exact byte spans and complete consumption. Tests cover
typed metadata and synthetic missing/unknown values, duplicate dependencies,
locale-table separation, malformed/zero handles, invalid text, all exposed
resource limits, trailing/truncated data and stream ownership.

This establishes structural agreement with the pinned reference for these files,
not an independent semantic interpretation, universal schema support, or support
for compressed/historical map headers. The original Python roundtrip checks remain
separate and offline; .NET tests neither regenerate baselines nor invoke Python.
See [performance measurements](BENCHMARKS.md) for the new parser's benchmark scope.
