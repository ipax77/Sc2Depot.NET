using System.Numerics;
using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>A typed summary retaining every decoded root and original player position.</summary>
public sealed class GameSummary
{
    private readonly Lazy<SummaryLobbyAttributes> lobbyAttributes;

    internal GameSummary(S2gsStructure structure)
    {
        Roots = Array.AsReadOnly(Array.ConvertAll(structure.Roots, root => new SummaryValue(root)));
        SummaryValue data = Roots[0];
        lobbyAttributes = new(() => new SummaryLobbyAttributes(data));
        Map = data.GetField("m_mapLink") is SummaryValue map ? new(map) : null;
        MapNameReference = data.GetField("m_workingSet")?.GetField("m_name") is SummaryValue name ? new(name) : null;
        Instance = data.GetField("m_instanceHandle") is SummaryValue instance ? new(instance) : null;
        SimulationTime = data.GetField("m_simulationTime")?.Number;
        EndTime = data.GetField("m_endTime")?.Number;
        Players = Array.AsReadOnly((data.GetField("m_playerList")?.Items ?? [])
            .Select((player, slot) => new SummaryPlayer(slot, player)).ToArray());
        ResultPlayers = Array.AsReadOnly((Roots[2].GetField("m_playerList")?.Items ?? [])
            .Select(player => new SummaryPlayerObject(player)).ToArray());
        Statistics = new(Roots, ResultPlayers);
        Localization = new(data.GetField("m_workingSet"));
        ConsumedBytes = structure.ConsumedBytes;
    }

    /// <summary>Gets the map link, or null when absent. No external map lookup is performed.</summary>
    public SummaryMap? Map { get; }

    /// <summary>Gets the unresolved title reference, or null when absent; localization belongs to callers.</summary>
    public SummaryStringReference? MapNameReference { get; }

    /// <summary>Gets the game-server instance handle, or null when absent. This is not a lobby advert identifier.</summary>
    public SummaryInstanceHandle? Instance { get; }

    /// <summary>Gets the original simulation clock without speed scaling or wall-clock conversion.</summary>
    public BigInteger? SimulationTime { get; }

    /// <summary>Gets the original end-time integer without conversion to DateTime or range narrowing.</summary>
    public BigInteger? EndTime { get; }

    /// <summary>Gets every summary-player slot in wire order, including empty, computer, and observer slots.</summary>
    public IReadOnlyList<SummaryPlayer> Players { get; }

    /// <summary>Gets the separate result-player list in its own wire order; it is not joined or compacted.</summary>
    public IReadOnlyList<SummaryPlayerObject> ResultPlayers { get; }

    /// <summary>Gets statistic definitions, instances, and every sample, associated by namespace and ID.</summary>
    public SummaryStatistics Statistics { get; }

    /// <summary>Gets the lobby definitions and working-set selections, projected once on first access.</summary>
    public SummaryLobbyAttributes LobbyAttributes => lobbyAttributes.Value;

    /// <summary>Gets original locale/file tables and caller-supplied localization support.</summary>
    public SummaryLocalization Localization { get; }

    /// <summary>Gets every complete raw root, including definitions and all instance lists.</summary>
    public IReadOnlyList<SummaryValue> Roots { get; }

    /// <summary>Gets the exact number of consumed inflated bytes.</summary>
    public int ConsumedBytes { get; }
}

/// <summary>A map link with all entries, including unknown entry types.</summary>
public sealed class SummaryMap
{
    internal SummaryMap(SummaryValue raw)
    {
        Raw = raw;
        VariantIndex = raw.GetField("m_variantIndex")?.Number;
        Speed = raw.GetField("m_speed")?.FourCC;
        Entries = Array.AsReadOnly((raw.GetField("m_extraEntries")?.Items ?? [])
            .Select(entry => new SummaryMapEntry(entry)).ToArray());
    }

    /// <summary>Gets the original map-link structure, including unknown fields and absence information.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the original variant index, or null when absent.</summary>
    public BigInteger? VariantIndex { get; }

    /// <summary>Gets the raw speed code without inferring a clock multiplier.</summary>
    public FourCC? Speed { get; }

    /// <summary>Gets map entries in original order without dropping dependencies or unknown entry types.</summary>
    public IReadOnlyList<SummaryMapEntry> Entries { get; }
}

/// <summary>A map-link entry with its original identifier, version, and type.</summary>
public sealed class SummaryMapEntry
{
    internal SummaryMapEntry(SummaryValue raw)
    {
        Raw = raw;
        Id = raw.GetField("m_handle")?.GetField("m_id")?.Number;
        Version = raw.GetField("m_handle")?.GetField("m_version")?.Number;
        Type = raw.GetField("m_type")?.Enum;
    }

    /// <summary>Gets the original entry and handle, preserving missing and unknown fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the original map identifier, or null when absent.</summary>
    public BigInteger? Id { get; }

    /// <summary>Gets the original packed version integer without interpreting its components.</summary>
    public BigInteger? Version { get; }

    /// <summary>Gets the entry type, preserving unknown numeric codes.</summary>
    public SummaryEnumValue? Type { get; }
}

/// <summary>An unresolved string-table reference; no file slots or identifiers are renumbered.</summary>
public sealed class SummaryStringReference
{
    internal SummaryStringReference(SummaryValue raw)
    {
        Raw = raw;
        FileIndex = raw.GetField("m_fileIndex")?.Number;
        Id = raw.GetField("m_id")?.Number;
    }

    /// <summary>Gets the original reference, including optional color hints and unknown fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the original string-file table index, or null when absent.</summary>
    public BigInteger? FileIndex { get; }

    /// <summary>Gets the original string identifier, or null when absent.</summary>
    public BigInteger? Id { get; }
}

/// <summary>The original game-server instance identifier and raw server clock.</summary>
public sealed class SummaryInstanceHandle
{
    internal SummaryInstanceHandle(SummaryValue raw)
    {
        Raw = raw;
        InstanceId = raw.GetField("m_instanceId")?.Number;
        ServerLabel = raw.GetField("m_serverLabel")?.Number;
        ServerEpoch = raw.GetField("m_serverEpoch")?.Number;
    }

    /// <summary>Gets the original instance structure.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the instance identifier, or null when absent.</summary>
    public BigInteger? InstanceId { get; }

    /// <summary>Gets the server label, or null when absent.</summary>
    public BigInteger? ServerLabel { get; }

    /// <summary>Gets the raw server epoch, with no DateTime conversion.</summary>
    public BigInteger? ServerEpoch { get; }
}

/// <summary>One summary-player slot, independent of whether it is occupied.</summary>
public sealed class SummaryPlayer
{
    internal SummaryPlayer(int slot, SummaryValue raw)
    {
        Slot = slot;
        Raw = raw;
        PlayerObject = raw.GetField("m_playerObject") is SummaryValue player ? new(player) : null;
        SummaryValue? role = raw.GetField("m_role");
        Role = role?.Variant;
        Result = Role?.Name == "Participant" ? role?.Child?.GetField("m_resultCode")?.Enum : null;
        ActualRace = raw.GetField("m_actualRace")?.Child?.FourCC;
    }

    /// <summary>Gets the zero-based original position in the summary player list; empty slots count.</summary>
    public int Slot { get; }

    /// <summary>Gets the original player data, including game-specific data, missing fields, and unknown values.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the identity/object descriptor, or null when absent.</summary>
    public SummaryPlayerObject? PlayerObject { get; }

    /// <summary>Gets the role variant, preserving unknown tags. Watcher is distinct from a participant result code.</summary>
    public SummaryVariant? Role { get; }

    /// <summary>Gets the participant's result code, or null for a missing code or non-participant role.</summary>
    public SummaryEnumValue? Result { get; }

    /// <summary>Gets the summary's optional raw race code, preserving NUL/unknown codes without falling back to game data.</summary>
    public FourCC? ActualRace { get; }
}

/// <summary>A player, computer, empty slot, or unknown object variant, with its independent scope.</summary>
public sealed class SummaryPlayerObject
{
    internal SummaryPlayerObject(SummaryValue raw)
    {
        Raw = raw;
        Scope = raw.GetField("m_scope")?.Enum;
        SummaryValue? choice = raw.GetField("m_playerObjectType");
        ObjectType = choice?.Variant;
        Toon = ObjectType?.Name == "Player" && choice?.Child?.GetField("m_toonHandle") is SummaryValue toon
            ? new(toon) : null;
        Flag = ObjectType?.Name is "Computer" or "Empty" ? choice?.Child?.Boolean : null;
    }

    /// <summary>Gets the original object, including profile addresses and unknown choice payloads.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the raw attribute scope, which is not substituted for the list index.</summary>
    public SummaryEnumValue? Scope { get; }

    /// <summary>Gets the object variant's original tag and optional schema name.</summary>
    public SummaryVariant? ObjectType { get; }

    /// <summary>Gets a human player's toon handle when present; no identity is fabricated for other variants.</summary>
    public SummaryToonHandle? Toon { get; }

    /// <summary>Gets the original Boolean payload for Computer or Empty variants, without assigning extra meaning.</summary>
    public bool? Flag { get; }
}

/// <summary>A toon identity with lossless numeric components and a raw four-byte program code.</summary>
public sealed class SummaryToonHandle
{
    internal SummaryToonHandle(SummaryValue raw)
    {
        Raw = raw;
        Region = raw.GetField("m_region")?.Number;
        ProgramId = raw.GetField("m_programId")?.FourCC;
        Realm = raw.GetField("m_realm")?.Number;
        Id = raw.GetField("m_id")?.Number;
    }

    /// <summary>Gets the original toon handle, retaining unknown and absent fields.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the original region number, or null when absent.</summary>
    public BigInteger? Region { get; }

    /// <summary>Gets the original program code, including leading NUL bytes.</summary>
    public FourCC? ProgramId { get; }

    /// <summary>Gets the original realm number, or null when absent.</summary>
    public BigInteger? Realm { get; }

    /// <summary>Gets the full toon identifier without signed 64-bit narrowing.</summary>
    public BigInteger? Id { get; }
}
