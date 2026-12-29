# Localization and richer views (S08)

S08 adds original locale/file tables to `GameSummary.Localization`, a bounded
`S2mlStringTable` XML reader, parent relationships on statistic definitions, and
optional `summary.Statistics.CreateViews()` projections. The runtime remains
offline. The caller supplies localization files and selects fallback locales.

## Loading and resolving strings

```csharp
GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));

// The caller loads and, when needed, verifies content-addressed files.
using FileStream xml = File.OpenRead("strings.s2ml");
S2mlStringTable table = S2mlStringTable.Parse(xml); // Leaves xml open.
Dictionary<string, S2mlStringTable> tablesBySha256 = new()
{
    ["5b44ae248c7068c78683be88776e13796f5f614104da8e0456de02d0dc9148e4"] = table,
};

FourCC[] locales = [new(0x64654445), new(0x656E5553)]; // deDE, enUS
if (summary.MapNameReference is SummaryStringReference reference)
{
    SummaryLocalizedString title = summary.Localization.Resolve(reference, locales,
        file => tablesBySha256.GetValueOrDefault(file.Sha256!));
    Console.WriteLine(title.Text); // Null means unresolved; empty text is valid.
}
```

`Locales` preserves every original locale entry, including duplicate or missing
codes. Each `SummaryLocale` retains its `Index`, `Raw`, exact FourCC `Code`, and
all `Files`. File indices are never compacted. `SummaryStringFile` retains its
raw bytes and original `Index`; a 40-byte handle additionally exposes untrimmed
usage and region FourCCs, the lowercase SHA-256, and `IsZero` (all-zero hash).
Malformed-length handles remain present with null decoded components.

`Resolve` tries exact locale FourCCs in the caller's order. Duplicate locale
entries are tried in wire order. It skips out-of-range indices, malformed
handles, zero hashes, and non-S2ML usage codes. The resolver is called only for
usable S2ML handles and returns an already parsed table or null. Missing files
**and missing IDs** fall through to later entries/locales. An empty string stops
fallback. No implicit default locale, file-index substitution, map-title lookup,
game-data label, or inferred alias is added.

The result always preserves the original `Reference`. Successful results also
retain the source `Locale` and `File`; unresolved results have null text and
source. The raw reference distinguishes incomplete fields from ordinary missing
IDs. Resolver exceptions propagate. There is no hidden cache, network I/O,
content-hash verification, or enforcement of the XML region attribute: those
are caller policies. In particular, callers must associate the correct bytes
with the handle they resolve. Per-ID fallback matches the pinned Python tool;
it is not a claim to reproduce the client's reported whole-slot locale loading.

## S2ML input contract

`S2mlStringTable.Parse(Stream, maximumCharacters, maximumEntries)` reads one XML
document from the current stream position, including non-seekable short reads.
It always leaves the input open and does not restore its position. Default
limits are 4,194,304 XML characters including markup and 65,536 entries.
The character limit must be positive; the entry limit may be zero. These limits
are separate from `GameSummaryParseOptions` because XML loading is independent.

The accepted root is an unnamespaced `Locale`, with an optional `region`
attribute and direct `e` elements. Entry IDs are unsigned decimal uint32 values;
the result dictionary uses `BigInteger` keys to match summary references without
narrowing them. Missing, negative, oversized, or duplicate IDs are errors,
including alternate decimal spellings of the same ID. Nested entry markup is
rejected; escaped markup stays text. Empty text and CDATA are supported. XML
entities are decoded once, with standard XML line-ending normalization; no HTML
rendering or second unescape occurs. Comments and processing instructions are
ignored. Other attributes are not interpreted.

DTD processing and external entity resolution are prohibited. Malformed XML,
invalid structure/IDs, duplicates, and resource overflows throw
`InvalidDataException`. Null/unreadable streams and invalid limits throw argument
exceptions before reading; source I/O failures propagate. XML read-ahead may
advance the stream on failure. No partially parsed table is returned.

## Score groups and graph selections

Every definition now has an ordered `Containers` list. Each relationship exposes
its original index, complete nullable parent key, nullable order hint, and raw
node. Partial, unknown, repeated, and cyclic parent references are retained.

```csharp
SummaryStatisticViews views = summary.Statistics.CreateViews();
foreach (SummaryStatisticGroup group in views.ScoreGroups)
{
    foreach (SummaryStatisticRelationship row in group.OrderedChildren)
    {
        if (row.Definition.Key is StatisticKey key &&
            summary.Statistics.ByKey.TryGetValue(key, out SummaryStatistic? statistic))
        {
            // Every matching instance and slot remains available.
            foreach (SummaryStatisticInstance instance in statistic.Instances)
            {
                foreach (SummaryStatisticSeries series in instance.PlayerValues)
                {
                    BigInteger? last = series.Samples.Count == 0 ? null : series.Samples[^1].Value;
                    Console.WriteLine($"Slot {series.Slot}: {last}");
                }
            }
        }
    }
}
```

Add `using System.Numerics;` for the example's `BigInteger`. `CreateViews` returns
a new immutable projection per call; callers may retain it. It reuses existing
definitions, instances, series, and samples rather than copying their contents.

- `Relationships` includes every edge in definition/container order. `Parent`
  contains all matches from `Statistics.ByKey`, or null for an incomplete/unknown
  key. An instance-only parent has an empty definition list.
- `Groups` contains every HEADING and schema-known template definition in source
  order. `ScoreGroups` selects templates other than GRAPH/BUILD_ORDER. Empty
  groups and zero-only rows remain. Duplicate group definitions remain separate;
  groups sharing a key share their child lists.
- `Children` preserves direct edge order and duplicates. `OrderedChildren` sorts
  by ascending order hint, missing hints last, preserving source order for ties.
  Neither list recursively expands edges, so cycles cannot cause recursion.
- `Graphs` selects graph-template children plus VALUE keys with any multi-sample
  series, once per complete key in first-definition order. Each item retains all
  matching definitions and instances, including every slot and sample. Repeated
  or decreasing times and zero/missing values remain untouched. Labels are not
  used as keys, and no clock or value scaling is performed.

Unknown forms and references remain in raw statistics and relationships. A known
graph-template edge can select a child of unknown form; automatic multi-sample
selection requires a known VALUE form. Score/graph views do not infer units,
merge repeated instances, choose a winning duplicate definition, or invent labels.

## Build orders

`BuildOrders` selects keys with at least one EVENT definition directly attached
to a known BUILD_ORDER_TEMPLATE. It does not infer a build order from key prefixes
or unattached EVENT rows. Those samples remain available through `Statistics`.
Duplicate definitions/edges do not multiply entries; repeated instances do.

One `SummaryBuildOrder` is returned per original value-array slot with selected
samples. `Entries` retains instance/root and sample source order. Every entry
references its `Statistic`, `Instance`, `Series`, and unchanged `Sample`, retaining
the source key, slot, raw fields, and original sample position. Empty slots still
exist in the underlying instances; no slot is renumbered and no 64-entry cap is
imposed by this library.

The convenience interpretations follow the pinned build-96921 research:

| Property | Interpretation |
| --- | --- |
| `Supply` | Unscaled `Sample.Value` |
| `SupplyCap` | Low 16 bits of `Sample.MaximumValue`, only if within uint32 range |
| `SequenceNumber` | High 16 bits of that valid pair |
| `WholeGameSeconds` | Arithmetic `Sample.Time >> 12`, preserving a missing time as null |

Out-of-range or absent pairs produce null interpreted components; the raw integer
remains available. Q12 shifting is not a wall-clock conversion or speed correction.
Negative clocks keep arithmetic-shift behavior rather than being silently clamped.
`OrderedEntries` sorts by sequence, then raw time, missing values last at each
level, preserving source order for ties. This is an explicit library ordering
policy; unusual missing-data ordering need not match the Python presentation.

### Selecting the first result

`BuildOrders` includes samples from **every** instance-list root. A file can
contain a second copy of the result after an empty list. To display just the
first result, filter by the original root index. This keeps continuation chunks
within that result, including repeated keys in older files.

```csharp
int end = 3; // Instance-list roots start after data, definitions and players.
while (end < summary.Roots.Count &&
       summary.Roots[end].GetField("m_instanceList")?.Items is not { Count: 0 })
{
    end++;
}

var firstResult = summary.Statistics.CreateViews().BuildOrders
    .SelectMany(order => order.OrderedEntries)
    .Where(entry => entry.Instance.RootIndex < end);
```

Only a present, empty list ends this selection. If none occurs, all entries
survive. Filter `OrderedEntries` by root index because sequence sorting can
interleave the two copies. Each entry retains its original `Series.Slot`.
This caller-side interpretation follows [Talv's report](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/issues/7#issuecomment-8188460376).
See the [three-file comparison](SOURCES.md#repeated-build-orders-29-december-2026)
for the observed counts and limits.

## Evidence and remaining work

Four real S2ML files were retrieved on 3 December 2026 using handles from one
preserved Direct Strike summary. Their exact bytes, lengths, SHA-256s, locale
slots, and URLs are recorded in [the manifest](../samples/localization/manifest.json).
Every string agrees with both Python's independent XML parser and the pinned
reference loader. The German zero slots correctly fall back to English slot 12
for “Direct Strike.” All five summaries' locale slots and parent relationships
are compared with their unchanged structural references.

[Additional expectations](../samples/views/expected.json) contain localized
score/graph output for that real summary and build-order/score/graph output for a
clearly labelled synthetic binary. The pinned Python analyzer adds guessed alias
and layout labels; the S08 reference harness resets those to direct string-ref
resolution before producing expectations. The runtime does not implement these
guesses. The five original semantic baseline files are unchanged.

The synthetic build fixture checks Q12 truncation, packed pairs, source slots,
and sequence sorting against the reference. Adversarial wire tests additionally
cover duplicates, cycles, unknown parents/forms, partial keys, namespace
collisions, repeated instances, absent/out-of-range pairs, raw numeric extremes,
and stable ordering. The original Direct Strike corpus contains no build samples.

The remaining S08 gate is now satisfied by a [real co-op fixture](../samples/build-order/README.md)
from sc2reader: a 2019 Oblivion Express summary, 17 roots, and 128 build events.
Four additional hash-verified S2ML files resolve every event and the map title.
Every root boundary and raw event is checked with sc2reader's independent
schema-free decoder; its unchanged build-order method independently agrees on
all 128 labels, supply values, caps, whole-game-second clocks, and sequence numbers.
C# byte/stream tests compare every source position and ordered event. The existing
upstream first-event assertion (Probe) is also checked.

This validates one real historical co-op summary through independent
implementations, not a paired replay or new client-screen capture. Its caps are
all at most 255 (the independent legacy implementation uses an eight-bit mask),
clocks are nonnegative, and per-slot sequences are unique. Wider pairs, negative
clocks, and ambiguous ordering remain synthetic-test coverage.

S09 adds a [2012 melee/observer fixture](../samples/release-readiness/README.md)
with six Watcher roles and 128 events at slots 10/11. Its repeated statistic
instances demonstrate why lossless source retention matters: the pinned Python
semantic analyzer overwrites one instance and reports only 96 events. The C#
views retain all 128, checked against the full schema tree and sc2reader's
independent wire decoder, including each source position. No localization claim
is made for this additional fixture. Broader game-mode/historical coverage
remains later work; see the [support matrix](SUPPORTED_CASES.md).
See [benchmark measurements](BENCHMARKS.md) for parsing/view allocation costs.
