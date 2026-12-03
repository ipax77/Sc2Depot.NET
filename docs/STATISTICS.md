# Statistics API (S07)

Every successful `GameSummaryParser.Parse` now constructs `GameSummary.Statistics`
alongside the S06 map/player views. Statistics are projected from the dedicated
`Result::DefinitionListContainer` (root 1) and every `Result::InstanceListContainer`
(roots 3 onward). The unrelated attribute definitions in Summary::Data are not
mixed into this catalog. Both byte and stream entry points expose the same views.

```csharp
using Sc2GameSummary;

GameSummary summary = GameSummaryParser.Parse(File.ReadAllBytes("match.s2gs"));
foreach (SummaryStatistic statistic in summary.Statistics.ByKey.Values)
{
    Console.WriteLine($"{statistic.Key.Namespace}/{statistic.Key.Id}: " +
        $"{statistic.Definitions.Count} definitions, {statistic.Instances.Count} instances");
    foreach (SummaryStatisticInstance instance in statistic.Instances)
    {
        foreach (SummaryStatisticSeries series in instance.PlayerValues)
        {
            foreach (SummaryStatisticSample sample in series.Samples)
            {
                Console.WriteLine($"slot {series.Slot}, sample {sample.Index}: " +
                    $"value {sample.Value}, max/pair {sample.MaximumValue}, raw time {sample.Time}");
            }
        }
    }
}
```

## Keys, duplicates, and missing definitions

`StatisticKey` contains the complete `(Namespace, Id)` pair as `BigInteger`s.
Matching uses numeric equality of both components. The same ID in two namespaces
identifies two different statistics. No namespace is filtered out, and no ID,
name, form, unique tag, or display text is substituted for the complete key.

`Statistics.Definitions` preserves all definitions in source order.
`Statistics.Instances` preserves all instances in root/entry order. Definition
`Index`, instance `RootIndex`/`Index`, and each object's `Raw` node retain original
locations; empty instance-list roots still occupy their original root positions.

`Statistics.ByKey` indexes the union of complete definition and instance keys.
Each `SummaryStatistic` contains **lists** of matching definitions and instances:

- An instance without a definition has an empty `Definitions` list. Its slots
  and every sample are still present. Both unknown keys in each real fixture
  are retained this way.
- A definition without an instance has an empty `Instances` list.
- Duplicate definitions and repeated instances remain in source order. Nothing
  chooses a winning definition, overwrites an earlier instance, or merges series.
- A missing handle or missing namespace/ID produces a null `Key`. The item stays
  in the ordered source list, with its partial handle in `Raw`, but is not put in
  `ByKey`. Missing components are not replaced with zero or matched to each other.
- A complete `(0, 0)` key remains valid and distinct from absence. Lenient numeric
  values beyond schema bounds retain their full numeric identity.

The dictionary is read-only and its iteration order is unspecified. Use the
ordered source lists when source ordering matters. Indexed objects are the same
objects exposed by those lists, not independent copies of their samples.

## Slots and samples

An instance's `PlayerValues` contains every position of the original `m_values`
array, including empty sample lists. A series' `Slot` is that original zero-based
position. `ResultPlayer` references `GameSummary.ResultPlayers[Slot]` when that
descriptor exists; otherwise it is null and the series still survives. It is a
positional association, not a toon-handle or attribute-scope join. No join to
`GameSummary.Players` is inferred: S06 deliberately preserves that separate list.
Empty/computer/unknown descriptors and scopes do not compact or renumber values.

`Samples` retains every original sample in wire order and exposes its original
`Index`. The implementation does not select just the final value, aggregate,
sort, deduplicate equal times, reject decreasing times, filter zeros, or drop
samples with missing fields. Missing `m_values` yields an empty typed list, while
the raw instance distinguishes it from a present empty list.

Each `SummaryStatisticSample` exposes nullable `BigInteger` properties:

| Property | Original field | Interpretation |
| --- | --- | --- |
| `Value` | `m_value` | Unscaled stored number; null if missing |
| `MaximumValue` | Optional `m_maxValue` | Raw maximum/packed pair; no unpacking or fabricated default |
| `Time` | `m_time` | Original clock integer; no inferred units or conversion |

An explicitly absent Optional and a missing maximum both yield null in the typed
view, while `Raw.GetField("m_maxValue")` distinguishes them. A present zero is
distinct from both. Unknown sample fields and exact original bytes are accessible
through `Raw`. Bounds validation and resource limits follow the existing
[parser options](TYPED_SUMMARIES.md#limits-and-compatibility); strict schema bounds
remain optional, while the cumulative decoder budget always applies.

## Definition metadata and boundaries

Definitions expose the complete key, original name bytes, form enum, flags,
optional unique FourCC, and optional unresolved visual text reference. Unknown
form numbers, unknown flag bits, non-UTF-8 name bytes in lenient mode, and NUL or
non-ASCII FourCC bytes are preserved. `NameBytes` is schema data, not a promise of
a localized display label. No replacement text or game-data label is invented.
Container relationships and order hints are now exposed in `Containers` (S08).
Art/tip metadata, achievement fields, and other unprojected fields remain in `Raw`.

Statistics construction is eager and bounded by the already decoded collection
and node counts. It adds typed objects and the key index to the retained raw tree;
managed allocations are measured in [BENCHMARKS.md](BENCHMARKS.md). Collections are
read-only and byte views follow the S06 owned-payload rules.

S08 adds [localized labels, score groups, graph views, and build orders](LOCALIZATION_AND_VIEWS.md).
The base statistics API does not assign units based on form, unpack supply/order pairs, infer
Direct Strike commanders, identify duplicate score rows, or promise independent
semantic correctness from matching the Python structural representation.

## Evidence

For each of the five preserved fixtures, tests compare all 643 definitions,
107 instances, and 1,380 samples with the unchanged structural JSON. They check
namespace/ID association, every slot and sample position, raw values/maxima/times,
and definition metadata. Each fixture includes 158 definitions outside namespace
999 and two instance keys without definitions.

Synthetic wire tests additionally cover matching IDs across different namespaces,
duplicate definitions, repeated instances across roots, definitions without data,
unknown definitions/forms, partial and missing handles, genuine zero keys,
unsigned extremes, empty and out-of-range player slots, independent player-list
ordering, repeated/decreasing clocks, zero/absent values, and unknown sample data.
The tests do not generate or replace reference expectations.
