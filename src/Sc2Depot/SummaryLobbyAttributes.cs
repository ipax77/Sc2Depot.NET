using System.Numerics;

namespace Sc2Depot;

/// <summary>Identifies a lobby attribute within a game summary.</summary>
/// <param name="Namespace">The original attribute namespace.</param>
/// <param name="Id">The identifier within that namespace.</param>
public readonly record struct LobbyAttributeKey(BigInteger Namespace, BigInteger Id)
{
    internal static LobbyAttributeKey? Read(SummaryValue? handle) =>
        handle?.GetField("m_nameSpace")?.Number is BigInteger space
        && handle.GetField("m_id")?.Number is BigInteger id ? new(space, id) : null;
}

/// <summary>Lobby attribute definitions and working-set instances in their original wire order.</summary>
public sealed class SummaryLobbyAttributes
{
    internal SummaryLobbyAttributes(SummaryValue data)
    {
        Definitions = Array.AsReadOnly((data.GetField("m_definitionList")?.Items ?? [])
            .Select((raw, index) => new LobbyAttributeDefinition(index, raw)).ToArray());

        // Repeated definitions are ambiguous. Keep them all, but never choose a table by order.
        Dictionary<LobbyAttributeKey, LobbyAttributeDefinition?> tables = [];
        foreach (LobbyAttributeDefinition definition in Definitions)
        {
            if (definition.Key is LobbyAttributeKey key && !tables.TryAdd(key, definition))
            {
                tables[key] = null;
            }
        }

        Instances = Array.AsReadOnly((data.GetField("m_workingSet")?.GetField("m_instances")?.Items ?? [])
            .Select((raw, index) =>
            {
                LobbyAttributeKey? key = LobbyAttributeKey.Read(raw.GetField("m_definitionHandle"));
                return new LobbyAttributeInstance(index, raw, key, key.HasValue ? tables.GetValueOrDefault(key.Value) : null);
            }).ToArray());
    }

    /// <summary>Gets all definitions, including duplicates, incomplete handles and unused tables.</summary>
    public IReadOnlyList<LobbyAttributeDefinition> Definitions { get; }

    /// <summary>Gets all instances, including repeated handles and unknown data variants.</summary>
    public IReadOnlyList<LobbyAttributeInstance> Instances { get; }

    /// <summary>Finds a single working-set instance without choosing between repeated instances.</summary>
    /// <param name="key">The complete namespace and ID.</param>
    /// <returns>The unique instance, or null if the key is absent or repeated.</returns>
    public LobbyAttributeInstance? FindInstance(LobbyAttributeKey key)
    {
        LobbyAttributeInstance? match = null;
        foreach (LobbyAttributeInstance instance in Instances)
        {
            if (instance.Key == key)
            {
                if (match is not null)
                {
                    return null;
                }

                match = instance;
            }
        }

        return match;
    }
}

/// <summary>A lobby attribute definition and its local option table.</summary>
public sealed class LobbyAttributeDefinition
{
    internal LobbyAttributeDefinition(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Key = LobbyAttributeKey.Read(raw.GetField("m_handle"));
        TextReference = ReadText(raw);
        Entries = Array.AsReadOnly((raw.GetField("m_table")?.Items ?? [])
            .Select((entry, position) => new LobbyAttributeEntry(position, entry)).ToArray());
    }

    /// <summary>Gets the zero-based position in the definition list.</summary>
    public int Index { get; }

    /// <summary>Gets the complete original definition, including defaults and restrictions.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the complete handle, or null when either component is missing.</summary>
    public LobbyAttributeKey? Key { get; }

    /// <summary>Gets the optional unresolved display text reference.</summary>
    public SummaryStringReference? TextReference { get; }

    /// <summary>Gets the local entries in wire order without discarding missing or repeated codes.</summary>
    public IReadOnlyList<LobbyAttributeEntry> Entries { get; }

    internal static SummaryStringReference? ReadText(SummaryValue raw) =>
        raw.GetField("m_visual")?.GetField("m_text")?.Child is SummaryValue text ? new(text) : null;
}

/// <summary>One option in an attribute definition's local table.</summary>
public sealed class LobbyAttributeEntry
{
    internal LobbyAttributeEntry(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Code = raw.GetField("m_code")?.FourCC;
        TextReference = LobbyAttributeDefinition.ReadText(raw);
    }

    /// <summary>Gets the zero-based position in the definition's table.</summary>
    public int Index { get; }

    /// <summary>Gets the complete original table entry.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the exact four-byte code, or null when absent.</summary>
    public FourCC? Code { get; }

    /// <summary>Gets the optional unresolved display text reference.</summary>
    public SummaryStringReference? TextReference { get; }
}

/// <summary>A working-set instance containing a game selection or an ordered list of slot selections.</summary>
public sealed class LobbyAttributeInstance
{
    internal LobbyAttributeInstance(int index, SummaryValue raw, LobbyAttributeKey? key, LobbyAttributeDefinition? definition)
    {
        Index = index;
        Raw = raw;
        Key = key;
        Definition = definition;
        SummaryValue? data = raw.GetField("m_data");
        Variant = data?.Variant;
        Selections = Variant?.Name switch
        {
            "game" when data?.Child is SummaryValue game =>
                Array.AsReadOnly<LobbyAttributeSelection>([new(null, game, definition)]),
            "slot" when data?.Child?.Items is { } slots =>
                Array.AsReadOnly(slots.Select((item, scope) => new LobbyAttributeSelection(scope, item, definition)).ToArray()),
            _ => [],
        };
    }

    /// <summary>Gets the zero-based position in the working set's instance list.</summary>
    public int Index { get; }

    /// <summary>Gets the original instance, including any unknown choice payload.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the complete definition handle, or null when either component is missing.</summary>
    public LobbyAttributeKey? Key { get; }

    /// <summary>Gets the unique matching definition, or null for missing, incomplete or ambiguous matches.</summary>
    public LobbyAttributeDefinition? Definition { get; }

    /// <summary>Gets the original data choice, including unknown tags, or null when absent.</summary>
    public SummaryVariant? Variant { get; }

    /// <summary>Gets one game choice, every slot in wire order, or an empty list for absent or unknown data.</summary>
    public IReadOnlyList<LobbyAttributeSelection> Selections { get; }

    /// <summary>Looks up a slot selection by the player's recorded attribute scope, regardless of role.</summary>
    /// <param name="player">A player from this summary. No player position or identity fallback is used.</param>
    /// <returns>The selection, possibly unresolved, or null for a non-slot instance or a missing or invalid scope.</returns>
    public LobbyAttributeSelection? ForPlayer(SummaryPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);
        // Only SLOT1 through SLOT16 are player scopes in the pinned schema.
        return Variant?.Name == "slot" && player.PlayerObject?.Scope?.Value is BigInteger scope
            && scope >= 0 && scope < 16 && scope < Selections.Count ? Selections[(int)scope] : null;
    }
}

/// <summary>A recorded selection, retaining the original index even when no entry can be resolved.</summary>
public sealed class LobbyAttributeSelection
{
    internal LobbyAttributeSelection(int? scope, SummaryValue raw, LobbyAttributeDefinition? definition)
    {
        Scope = scope;
        Raw = raw;
        Index = raw.GetField("m_index")?.Number;
        Baked = raw.GetField("m_baked")?.Boolean;
        if (definition is not null && Index is BigInteger index && index >= 0 && index < definition.Entries.Count)
        {
            Entry = definition.Entries[(int)index];
        }
    }

    /// <summary>Gets the zero-based slot array position, or null for a game-wide choice.</summary>
    public int? Scope { get; }

    /// <summary>Gets the original selection structure.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the encoded table index without narrowing, or null when absent.</summary>
    public BigInteger? Index { get; }

    /// <summary>Gets the original baked flag, or null when absent.</summary>
    public bool? Baked { get; }

    /// <summary>Gets the selected entry when the definition is unique and the index is in range.</summary>
    public LobbyAttributeEntry? Entry { get; }

    /// <summary>Gets the selected entry's exact code, or null if unresolved or missing.</summary>
    public FourCC? Code => Entry?.Code;
}
