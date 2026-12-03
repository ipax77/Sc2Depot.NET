using System.Numerics;

namespace Sc2GameSummary;

/// <summary>Optional display-oriented selections retaining source objects and all their samples.</summary>
public sealed class SummaryStatisticViews
{
    internal SummaryStatisticViews(SummaryStatistics statistics)
    {
        Relationships = Array.AsReadOnly(statistics.Definitions.SelectMany(definition => definition.Containers
            .Select(container => new SummaryStatisticRelationship(definition, container,
                container.Key is StatisticKey key && statistics.ByKey.TryGetValue(key, out SummaryStatistic? parent) ? parent : null)))
            .ToArray());
        ILookup<StatisticKey, SummaryStatisticRelationship> children = Relationships
            .Where(item => item.Container.Key.HasValue).ToLookup(item => item.Container.Key!.Value);
        Dictionary<StatisticKey, IReadOnlyList<SummaryStatisticRelationship>> sourceChildren = children
            .ToDictionary(group => group.Key, group => (IReadOnlyList<SummaryStatisticRelationship>)Array.AsReadOnly(group.ToArray()));
        Dictionary<StatisticKey, IReadOnlyList<SummaryStatisticRelationship>> orderedChildren = children
            .ToDictionary(group => group.Key, group => (IReadOnlyList<SummaryStatisticRelationship>)Array.AsReadOnly(group
                .OrderBy(child => child.Container.OrderHint is null).ThenBy(child => child.Container.OrderHint).ToArray()));
        Groups = Array.AsReadOnly(statistics.Definitions
            .Where(definition => definition.Form?.Name == "HEADING" || IsTemplate(definition))
            .Select(definition => new SummaryStatisticGroup(definition,
                definition.Key is StatisticKey key ? sourceChildren.GetValueOrDefault(key, []) : [],
                definition.Key is StatisticKey orderKey ? orderedChildren.GetValueOrDefault(orderKey, []) : []))
            .ToArray());
        ScoreGroups = Array.AsReadOnly(Groups.Where(group => IsTemplate(group.Definition)
            && group.Definition.Form?.Name is not ("GRAPH_TEMPLATE" or "BUILD_ORDER_TEMPLATE")).ToArray());

        HashSet<StatisticKey> graphParents = Groups.Where(group => group.Definition.Form?.Name == "GRAPH_TEMPLATE")
            .Where(group => group.Definition.Key.HasValue).Select(group => group.Definition.Key!.Value).ToHashSet();
        HashSet<StatisticKey> buildParents = Groups.Where(group => group.Definition.Form?.Name == "BUILD_ORDER_TEMPLATE")
            .Where(group => group.Definition.Key.HasValue).Select(group => group.Definition.Key!.Value).ToHashSet();
        HashSet<StatisticKey> graphKeys = Relationships
            .Where(item => item.Container.Key is StatisticKey key && graphParents.Contains(key) && item.Definition.Key.HasValue)
            .Select(item => item.Definition.Key!.Value).ToHashSet();
        HashSet<StatisticKey> eventKeys = Relationships
            .Where(item => item.Container.Key is StatisticKey key && buildParents.Contains(key)
                && item.Definition.Form?.Name == "EVENT" && item.Definition.Key.HasValue)
            .Select(item => item.Definition.Key!.Value).ToHashSet();
        Graphs = Array.AsReadOnly(statistics.Definitions.Where(definition => definition.Key.HasValue)
            .Select(definition => definition.Key!.Value).Distinct().Select(key => statistics.ByKey[key])
            .Where(statistic => graphKeys.Contains(statistic.Key)
                || (statistic.Definitions.Any(definition => definition.Form?.Name == "VALUE")
                    && statistic.Instances.Any(instance => instance.PlayerValues.Any(series => series.Samples.Count > 1))))
            .ToArray());

        List<SummaryBuildOrderEntry> events = [];
        foreach (SummaryStatisticInstance instance in statistics.Instances)
        {
            if (instance.Key is not StatisticKey key || !eventKeys.Contains(key))
            {
                continue;
            }

            SummaryStatistic statistic = statistics.ByKey[key];
            foreach (SummaryStatisticSeries series in instance.PlayerValues)
            {
                events.AddRange(series.Samples.Select(sample => new SummaryBuildOrderEntry(statistic, instance, series, sample)));
            }
        }

        BuildOrders = Array.AsReadOnly(events.GroupBy(entry => entry.Series.Slot).OrderBy(group => group.Key)
            .Select(group => new SummaryBuildOrder(group.Key, Array.AsReadOnly(group.ToArray()))).ToArray());
    }

    /// <summary>Gets every parent edge in definition/container order, including unresolved, duplicate, and cyclic edges.</summary>
    public IReadOnlyList<SummaryStatisticRelationship> Relationships { get; }

    /// <summary>Gets headings and known templates in definition order. Edges are not recursively expanded.</summary>
    public IReadOnlyList<SummaryStatisticGroup> Groups { get; }

    /// <summary>Gets known templates other than graph/build-order templates, including empty groups and zero-only rows.</summary>
    public IReadOnlyList<SummaryStatisticGroup> ScoreGroups { get; }

    /// <summary>
    /// Gets graph-template child keys plus multi-sample VALUE keys, once each in first-definition order.
    /// Every definition, instance, original slot, raw clock, and sample is retained; units are not converted.
    /// </summary>
    public IReadOnlyList<SummaryStatistic> Graphs { get; }

    /// <summary>Gets slots with EVENT samples attached directly to a known BUILD_ORDER_TEMPLATE, in slot order.</summary>
    public IReadOnlyList<SummaryBuildOrder> BuildOrders { get; }

    private static bool IsTemplate(SummaryStatisticDefinition definition) =>
        definition.Form?.Name?.EndsWith("_TEMPLATE", StringComparison.Ordinal) == true;
}

/// <summary>A child definition's explicit edge to a parent key, without guessing missing parents.</summary>
/// <param name="Definition">The child definition, including its original index.</param>
/// <param name="Container">The original parent reference and ordering hint.</param>
/// <param name="Parent">All matching parent definitions/instances, or null if the key is incomplete or unknown.</param>
public sealed record SummaryStatisticRelationship(SummaryStatisticDefinition Definition, SummaryStatisticContainer Container, SummaryStatistic? Parent);

/// <summary>A template or heading and its direct child relationships.</summary>
public sealed class SummaryStatisticGroup
{
    internal SummaryStatisticGroup(SummaryStatisticDefinition definition, IReadOnlyList<SummaryStatisticRelationship> children,
        IReadOnlyList<SummaryStatisticRelationship> orderedChildren)
    {
        Definition = definition;
        Children = children;
        OrderedChildren = orderedChildren;
    }

    /// <summary>Gets this exact source definition, preserving duplicate keys.</summary>
    public SummaryStatisticDefinition Definition { get; }

    /// <summary>Gets direct edges in source order, preserving duplicates and missing order hints.</summary>
    public IReadOnlyList<SummaryStatisticRelationship> Children { get; }

    /// <summary>Gets edges sorted by order hint, missing hints last, with stable source ordering for ties.</summary>
    public IReadOnlyList<SummaryStatisticRelationship> OrderedChildren { get; }
}

/// <summary>All selected build-order samples for one original player-value slot.</summary>
public sealed class SummaryBuildOrder
{
    internal SummaryBuildOrder(int slot, IReadOnlyList<SummaryBuildOrderEntry> entries)
    {
        Slot = slot;
        Entries = entries;
        OrderedEntries = Array.AsReadOnly(entries.OrderBy(entry => entry.SequenceNumber is null)
            .ThenBy(entry => entry.SequenceNumber).ThenBy(entry => entry.Sample.Time is null)
            .ThenBy(entry => entry.Sample.Time).ToArray());
    }

    /// <summary>Gets the original value-array slot; empty or unavailable player descriptors do not renumber it.</summary>
    public int Slot { get; }

    /// <summary>Gets entries in instance/sample source order, without imposing an entry cap.</summary>
    public IReadOnlyList<SummaryBuildOrderEntry> Entries { get; }

    /// <summary>Gets entries by sequence then raw time, missing values last, with stable source ordering for ties.</summary>
    public IReadOnlyList<SummaryBuildOrderEntry> OrderedEntries { get; }
}

/// <summary>A build-order sample with optional Q12-clock and unsigned packed-pair interpretations.</summary>
public sealed class SummaryBuildOrderEntry
{
    internal SummaryBuildOrderEntry(SummaryStatistic statistic, SummaryStatisticInstance instance,
        SummaryStatisticSeries series, SummaryStatisticSample sample)
    {
        Statistic = statistic;
        Instance = instance;
        Series = series;
        Sample = sample;
        if (sample.MaximumValue is BigInteger pair && pair >= 0 && pair <= uint.MaxValue)
        {
            SupplyCap = (ushort)(pair & ushort.MaxValue);
            SequenceNumber = (ushort)(pair >> 16);
        }
    }

    /// <summary>Gets all definitions and instances sharing this entry's key.</summary>
    public SummaryStatistic Statistic { get; }

    /// <summary>Gets the source instance, including its root and entry positions.</summary>
    public SummaryStatisticInstance Instance { get; }

    /// <summary>Gets the source slot and optional result-player descriptor.</summary>
    public SummaryStatisticSeries Series { get; }

    /// <summary>Gets the unchanged raw sample, including values outside semantic bounds.</summary>
    public SummaryStatisticSample Sample { get; }

    /// <summary>Gets the stored supply count without scaling or narrowing.</summary>
    public BigInteger? Supply => Sample.Value;

    /// <summary>Gets the low unsigned 16 bits of a valid uint32 pair, or null when absent/out of range.</summary>
    public ushort? SupplyCap { get; }

    /// <summary>Gets the high unsigned 16 bits of a valid uint32 pair, or null when absent/out of range.</summary>
    public ushort? SequenceNumber { get; }

    /// <summary>Gets the client-style arithmetic Q12 shift (raw time &gt;&gt; 12), not wall-clock seconds.</summary>
    public BigInteger? WholeGameSeconds => Sample.Time >> 12;
}
