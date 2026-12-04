# Map-information API (S13, added in 1.0)

Version 1.0 adds offline `.s2mi` decoding through `MapInfoParser`,
`MapInfoParseOptions`, and `MapInfo`. This is separate from the `MapInfo` member
inside an SC2 map archive and from `.s2mh` map headers. It is not in the published
`0.1.0-preview.1` package; see [publication status](RELEASE_READINESS.md) and
[compatibility policy](COMPATIBILITY.md). S14 also provides [CLI JSON export](CLI.md), including explicit
legacy-suffix acceptance.

```csharp
using Sc2Depot;

MapInfo info = MapInfoParser.Parse(File.ReadAllBytes("map.s2mi"));
Console.WriteLine($"{info.Id}, raw version {info.Version}: {info.Name}");
Console.WriteLine($"Header hash: {info.HeaderHandle?.Sha256}");

using FileStream stream = File.OpenRead("map.s2mi");
MapInfo streamed = MapInfoParser.Parse(stream); // Leaves stream open.
```

## Input and ownership

`Parse(ReadOnlyMemory<byte>, MapInfoParseOptions? = null)` and
`Parse(Stream, MapInfoParseOptions? = null)` decode one plain-BSN
`Battlenet::S2Map::Info` root using the embedded build-96921 **Battlenet_Client**
catalog. The schema resolves `InfoBase` and other DynArray aliases transparently.
The Battlenet catalog used by S2MH is not interchangeable with this catalog.
No decompression, schema selection, file/network access, or header fetching occurs.

The byte overload checks its limit before copying, and owns the accepted bytes.
The stream overload reads from the current position through EOF without seeking,
supports short reads, and owns its buffer. Neither success nor failure closes or
rewinds the caller's stream. A size failure reads at most one byte past the budget.
Returned memory views must not be modified through low-level APIs.

Empty/truncated input, wrong wire types, ZpmC containers, exhausted budgets and
disallowed trailing content throw `InvalidDataException`. Invalid limit settings
throw `ArgumentOutOfRangeException`. Null/unreadable streams throw argument
exceptions; source `IOException` instances propagate unchanged. BSN structs have
no type identifier: a sparse or structurally compatible unrelated struct cannot
always be distinguished from map information. Missing fields are preserved.

## Legacy suffix policy

By default the root must consume the entire input. The pinned reference describes
older S2MI artifacts carrying one byte after the root. The preserved legacy
fixture demonstrates this with byte `74` (hex); it remains part of the original
content-addressed file. To read such artifacts explicitly:

```csharp
MapInfo legacy = MapInfoParser.Parse(File.ReadAllBytes("legacy.s2mi"),
    new MapInfoParseOptions { AllowLegacyTrailingByte = true });
ReadOnlyMemory<byte> original = legacy.InputBytes;
ReadOnlyMemory<byte> suffix = legacy.TrailingBytes;
```

The option accepts **at most one** uninterpreted byte of any value. It does not
recognize an originating build or prove a suffix is legitimate. Two or more
trailing bytes, including another complete root, still fail. `ConsumedBytes`
is the root's byte count; `Raw.WireBytes` covers that root, while `InputBytes`
retains the complete file and `TrailingBytes` exposes the suffix separately.
The whole file, including its suffix, is subject to `MaxInputBytes`. This policy
is independent of `StrictSchemaBounds`.

## Limits

`MapInfoParseOptions` is an immutable record with mandatory resource budgets:

| Setting | Default | Valid range / meaning |
| --- | ---: | --- |
| `MaxInputBytes` | 16 MiB | Nonnegative; entire input, including a suffix |
| `MaxDepth` | 64 | 0–128; root depth is zero |
| `MaxNodes` | 1,000,000 | Positive; includes missing-field records |
| `MaxCollectionLength` | 1,000,000 | Nonnegative; collection sizes, including absent fields |
| `MaxBlobBytes` | 16 MiB | Nonnegative; per blob/string/bit-array storage |
| `MaxVarintBytes` | 10 | 1–128; encoded integer length |
| `StrictSchemaBounds` | false | Optional pinned bounds and string validity checks |
| `AllowLegacyTrailingByte` | false | Explicit single-byte suffix acceptance |

See the shared [BSN contract](BSN_DECODER.md) for wire and schema policies.

## Metadata and raw fidelity

`Id`, packed `Version`, `MapSize`, `UploadTime`, `CreatedTime`, `LastPublishTime`,
and `FirstPublicPublishTime` retain nullable `BigInteger` values. No integer is
narrowed, size unit assigned, or clock converted to an epoch/timezone. Missing,
explicitly unset, and zero values remain distinguishable through `Raw`.

`Name` retains valid UTF-8 exactly, including empty text and NULs. Missing/invalid
text yields null, while `NameBytes` preserves invalid bytes in lenient mode.
Strict schema bounds reject invalid UTF-8. `MainLocale` retains the optional
FourCC without trimming or selecting a localization table.

`HeaderHandle` is a `DepotCacheHandle`: exactly 40 bytes expose usage, region and
hash; malformed and zero handles retain their bytes. No linked header is loaded.
`IsMod`, `IsMelee`, `IsExtensionMod`, `IsLatestVersion`, `IsPrivate`, and `IsLocked`
are stored flags, not inferred classifications or remotely verified state.

`AuthorToonName`, `AuthorToonHandle`, and `ProfileRecordAddress` expose their
complete structures. `ClusterParent` exposes its optional raw numeric value.
`Labels` and `ClusterChildren` are read-only
ordered lists retaining duplicates; absent lists appear empty with absence still
recorded in `Raw`. The full root retains every other field, including
`m_authorRealName`, additional flags, unknown tags and missing-field records.
No author identity, label meaning, or cluster relationship is inferred or fetched.
The existing `SummaryValue` name is reused for lossless raw access.

## Evidence

Four unchanged [cache fixtures](../samples/map-info/README.md) cover an official
mod, a historical suffix, a long map name and Direct Strike TE. Both public input
overloads are compared against every node of pinned Python structural output,
with hashes, spans and exact root/suffix boundaries checked offline. Synthetic
tests cover unknown/missing data, duplicate lists, invalid text, malformed/zero
handles, raw numeric extremes, all limits, stream failures and suffix policy.

These establish structural agreement for the preserved files, not independent
semantic validation, universal schema compatibility, or support for compressed
inputs. Normal .NET tests never fetch files, run Python or regenerate baselines.
See [benchmark measurements](BENCHMARKS.md) for performance scope.
