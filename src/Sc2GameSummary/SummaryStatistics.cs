using System.Collections.Frozen;
using System.Numerics;

namespace Sc2GameSummary;

/// <summary>A statistic's complete identity; neither component is narrowed or defaulted.</summary>
/// <param name="Namespace">The original namespace number.</param>
/// <param name="Id">The original identifier within that namespace.</param>
public readonly record struct StatisticKey(BigInteger Namespace, BigInteger Id)
{
    internal static StatisticKey? Read(SummaryValue raw)
    {
        SummaryValue? handle = raw.GetField("m_handle");
        return handle?.GetField("m_nameSpace")?.Number is BigInteger space
            && handle.GetField("m_id")?.Number is BigInteger id ? new(space, id) : null;
    }
}

/// <summary>Lossless statistic projection with ordered source lists and an index of complete keys.</summary>
public sealed class SummaryStatistics
{
    internal SummaryStatistics(IReadOnlyList<SummaryValue> roots, IReadOnlyList<SummaryPlayerObject> resultPlayers)
    {
        Definitions = Array.AsReadOnly((roots[1].GetField("m_definitionList")?.Items ?? [])
            .Select((raw, index) => new SummaryStatisticDefinition(index, raw)).ToArray());
        List<SummaryStatisticInstance> instances = [];
        for (int rootIndex = 3; rootIndex < roots.Count; rootIndex++)
        {
            IReadOnlyList<SummaryValue> values = roots[rootIndex].GetField("m_instanceList")?.Items ?? [];
            for (int index = 0; index < values.Count; index++)
            {
                instances.Add(new(rootIndex, index, values[index], resultPlayers));
            }
        }

        Instances = instances.AsReadOnly();
        ILookup<StatisticKey, SummaryStatisticDefinition> definitionGroups = Definitions
            .Where(item => item.Key.HasValue).ToLookup(item => item.Key!.Value);
        ILookup<StatisticKey, SummaryStatisticInstance> instanceGroups = Instances
            .Where(item => item.Key.HasValue).ToLookup(item => item.Key!.Value);
        ByKey = definitionGroups.Select(group => group.Key).Union(instanceGroups.Select(group => group.Key))
            .ToFrozenDictionary(key => key, key => new SummaryStatistic(key,
                Array.AsReadOnly(definitionGroups[key].ToArray()), Array.AsReadOnly(instanceGroups[key].ToArray())));
    }

    /// <summary>Gets all definitions in source order, including duplicates and incomplete handles.</summary>
    public IReadOnlyList<SummaryStatisticDefinition> Definitions { get; }

    /// <summary>Gets all instances in root/entry order, including repeats, unknown definitions, and incomplete handles.</summary>
    public IReadOnlyList<SummaryStatisticInstance> Instances { get; }

    /// <summary>
    /// Gets complete keys from either list, with all matching definitions and instances.
    /// Incomplete handles remain in the ordered lists; dictionary iteration order is unspecified.
    /// </summary>
    public IReadOnlyDictionary<StatisticKey, SummaryStatistic> ByKey { get; }

    /// <summary>Creates score groups, graph selections, and build orders without modifying raw statistics.</summary>
    /// <returns>A new read-only projection; no localization or external lookup is performed.</returns>
    public SummaryStatisticViews CreateViews() => new(this);
}

/// <summary>All definitions and instances sharing one complete namespace/ID pair.</summary>
public sealed class SummaryStatistic
{
    internal SummaryStatistic(StatisticKey key, IReadOnlyList<SummaryStatisticDefinition> definitions,
        IReadOnlyList<SummaryStatisticInstance> instances)
    {
        Key = key;
        Definitions = definitions;
        Instances = instances;
    }

    /// <summary>Gets the complete original key.</summary>
    public StatisticKey Key { get; }

    /// <summary>Gets matching definitions in source order; empty means no definition was supplied.</summary>
    public IReadOnlyList<SummaryStatisticDefinition> Definitions { get; }

    /// <summary>Gets matching instances in root/entry order without merging samples or overwriting repeats.</summary>
    public IReadOnlyList<SummaryStatisticInstance> Instances { get; }
}

/// <summary>One statistic definition; display interpretation and localization are separate concerns.</summary>
public sealed class SummaryStatisticDefinition
{
    internal SummaryStatisticDefinition(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Key = StatisticKey.Read(raw);
        NameBytes = raw.GetField("m_name")?.Bytes;
        Form = raw.GetField("m_form")?.Enum;
        Flags = raw.GetField("m_flags")?.Number;
        UniqueTag = raw.GetField("m_uniqueTag")?.Child?.FourCC;
        TextReference = raw.GetField("m_visual")?.GetField("m_text")?.Child is SummaryValue text ? new(text) : null;
        Containers = Array.AsReadOnly((raw.GetField("m_containers")?.Items ?? [])
            .Select((container, position) => new SummaryStatisticContainer(position, container)).ToArray());
    }

    /// <summary>Gets the zero-based original position in the definition list.</summary>
    public int Index { get; }

    /// <summary>Gets the original structure, including containers, visual metadata, optional data, and unknown fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the complete handle, or null if its namespace or ID is absent; partial data remains in Raw.</summary>
    public StatisticKey? Key { get; }

    /// <summary>Gets original name bytes, or null when absent. No replacement decoding or display-name inference occurs.</summary>
    public ReadOnlyMemory<byte>? NameBytes { get; }

    /// <summary>Gets the raw form enum, including unknown numeric values.</summary>
    public SummaryEnumValue? Form { get; }

    /// <summary>Gets original flags, or null when absent, without interpreting unknown bits.</summary>
    public BigInteger? Flags { get; }

    /// <summary>Gets the optional raw unique FourCC tag, without a game-data lookup.</summary>
    public FourCC? UniqueTag { get; }

    /// <summary>Gets the optional unresolved visual text reference without changing its file index.</summary>
    public SummaryStringReference? TextReference { get; }

    /// <summary>Gets every parent relationship in wire order, including duplicate or unresolved handles.</summary>
    public IReadOnlyList<SummaryStatisticContainer> Containers { get; }
}

/// <summary>An original parent relationship and its optional ordering hint.</summary>
public sealed class SummaryStatisticContainer
{
    internal SummaryStatisticContainer(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Key = StatisticKey.Read(raw);
        OrderHint = raw.GetField("m_orderHint")?.Number;
    }

    /// <summary>Gets the original position in the definition's container list.</summary>
    public int Index { get; }

    /// <summary>Gets the original relationship, including incomplete handles and unknown fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the complete parent key, or null for an incomplete handle.</summary>
    public StatisticKey? Key { get; }

    /// <summary>Gets the original order hint, or null when absent.</summary>
    public BigInteger? OrderHint { get; }
}

/// <summary>One original instance and its complete per-slot value lists.</summary>
public sealed class SummaryStatisticInstance
{
    internal SummaryStatisticInstance(int rootIndex, int index, SummaryValue raw,
        IReadOnlyList<SummaryPlayerObject> resultPlayers)
    {
        RootIndex = rootIndex;
        Index = index;
        Raw = raw;
        Key = StatisticKey.Read(raw);
        PlayerValues = Array.AsReadOnly((raw.GetField("m_values")?.Items ?? [])
            .Select((values, slot) => new SummaryStatisticSeries(slot, values,
                slot < resultPlayers.Count ? resultPlayers[slot] : null)).ToArray());
    }

    /// <summary>Gets the zero-based original root index in GameSummary.Roots.</summary>
    public int RootIndex { get; }

    /// <summary>Gets the zero-based entry position within that root's instance list.</summary>
    public int Index { get; }

    /// <summary>Gets the complete original instance, including absent and unknown fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the complete handle, or null when either key component is missing.</summary>
    public StatisticKey? Key { get; }

    /// <summary>Gets every original value slot, including empty lists and positions beyond the available player descriptors.</summary>
    public IReadOnlyList<SummaryStatisticSeries> PlayerValues { get; }
}

/// <summary>All samples at one original position in an instance's player-values array.</summary>
public sealed class SummaryStatisticSeries
{
    internal SummaryStatisticSeries(int slot, SummaryValue raw, SummaryPlayerObject? resultPlayer)
    {
        Slot = slot;
        Raw = raw;
        ResultPlayer = resultPlayer;
        Samples = Array.AsReadOnly((raw.Items ?? [])
            .Select((sample, index) => new SummaryStatisticSample(index, sample)).ToArray());
    }

    /// <summary>Gets the zero-based original value-array index; empty slots are counted.</summary>
    public int Slot { get; }

    /// <summary>Gets the descriptor at the same ResultPlayers index, or null if unavailable; no identity/scope join is inferred.</summary>
    public SummaryPlayerObject? ResultPlayer { get; }

    /// <summary>Gets the original value-list array and its exact bytes.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets every sample in wire order, including zero/absent values and repeated or decreasing timestamps.</summary>
    public IReadOnlyList<SummaryStatisticSample> Samples { get; }
}

/// <summary>A raw statistic sample without clock conversion, scaling, sorting, or aggregation.</summary>
public sealed class SummaryStatisticSample
{
    internal SummaryStatisticSample(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Value = raw.GetField("m_value")?.Number;
        MaximumValue = raw.GetField("m_maxValue")?.Child?.Number;
        Time = raw.GetField("m_time")?.Number;
    }

    /// <summary>Gets the zero-based original index in the slot's sample list.</summary>
    public int Index { get; }

    /// <summary>Gets the original sample, distinguishing missing fields from explicit Optional absence.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the unscaled stored value, or null if missing. Zero and unknown values are retained.</summary>
    public BigInteger? Value { get; }

    /// <summary>Gets the raw optional maximum/packed pair, without unpacking or substituting a default.</summary>
    public BigInteger? MaximumValue { get; }

    /// <summary>Gets the original clock value, or null if missing. Units are not inferred from the statistic form.</summary>
    public BigInteger? Time { get; }
}
