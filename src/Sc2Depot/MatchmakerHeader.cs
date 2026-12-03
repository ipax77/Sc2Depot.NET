using System.Numerics;
using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>A matchmaker header with queue metadata and the complete lossless BSN tree.</summary>
public sealed class MatchmakerHeader
{
    internal MatchmakerHeader(BsnNode root)
    {
        Raw = new(root);
        SummaryValue? metadata = Raw.GetField("HeaderBase");
        SummaryValue? handle = Raw.GetField("m_handle");
        Region = handle?.GetField("m_region")?.Number;
        ProgramId = handle?.GetField("m_programId")?.FourCC;
        Id = handle?.GetField("m_id")?.Number;
        Version = handle?.GetField("m_version")?.Number;
        TeamSize = metadata?.GetField("m_teamSize")?.Number;
        TeamCount = metadata?.GetField("m_teamCount")?.Number;
        ComputerTeamCount = metadata?.GetField("m_computerTeamCount")?.Number;
        UiSortOrder = metadata?.GetField("m_uiSortOrder")?.Number;
        PremadeTeamsAttribute = metadata?.GetField("m_premadeTeamsAttribute")?.FourCC;
        IsActive = metadata?.GetField("m_active")?.Boolean;
        CountsTowardPopularity = metadata?.GetField("m_isCountsTowardPopularity")?.Boolean;
        AllowsArrangedTeams = metadata?.GetField("m_allowsArrangedTeams")?.Boolean;
        NameReference = metadata?.GetField("m_name") is SummaryValue nameReference ? new(nameReference) : null;
        ShortNameReference = metadata?.GetField("m_shortName") is SummaryValue shortNameReference ? new(shortNameReference) : null;
        DescriptionReference = metadata?.GetField("m_description") is SummaryValue descriptionReference ? new(descriptionReference) : null;
        Localization = new(metadata);
        Maps = Raw.GetField("m_maps")?.Items ?? Array.Empty<SummaryValue>();
        Tags = metadata?.GetField("m_tags")?.Items ?? Array.Empty<SummaryValue>();
        DefinitionHandles = metadata?.GetField("m_definitionHandleList")?.Items ?? Array.Empty<SummaryValue>();
        VisualFiles = metadata?.GetField("m_visualFiles")?.Items ?? Array.Empty<SummaryValue>();
        TournamentConfiguration = metadata?.GetField("m_tournamentConfig");
        AlliedCommanderSettings = metadata?.GetField("m_alliedCommanderSettings")?.Child;
    }

    /// <summary>Gets the complete root, including unknown fields, missing fields and original input bytes.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the exact consumed file size; raw offsets are relative to the plain-BSN input.</summary>
    public int ConsumedBytes => Raw.End;

    /// <summary>Gets the raw queue region without assigning a region label.</summary>
    public BigInteger? Region { get; }

    /// <summary>Gets the original program FourCC, including NUL bytes.</summary>
    public FourCC? ProgramId { get; }

    /// <summary>Gets the original queue identifier, or null when absent.</summary>
    public BigInteger? Id { get; }

    /// <summary>Gets the raw queue version without interpreting it as a client build.</summary>
    public BigInteger? Version { get; }

    /// <summary>Gets the stored m_teamSize value without narrowing or inference.</summary>
    public BigInteger? TeamSize { get; }

    /// <summary>Gets the stored m_teamCount value without narrowing or inference.</summary>
    public BigInteger? TeamCount { get; }

    /// <summary>Gets the stored m_computerTeamCount value without narrowing or inference.</summary>
    public BigInteger? ComputerTeamCount { get; }

    /// <summary>Gets the stored m_uiSortOrder value without narrowing or inference.</summary>
    public BigInteger? UiSortOrder { get; }

    /// <summary>Gets the original premade-teams attribute code.</summary>
    public FourCC? PremadeTeamsAttribute { get; }

    /// <summary>Gets the stored m_active flag; no live service state is checked.</summary>
    public bool? IsActive { get; }

    /// <summary>Gets the stored m_isCountsTowardPopularity flag; no live service state is checked.</summary>
    public bool? CountsTowardPopularity { get; }

    /// <summary>Gets the stored m_allowsArrangedTeams flag; no live service state is checked.</summary>
    public bool? AllowsArrangedTeams { get; }

    /// <summary>Gets the unresolved string reference; no S2QL resource is loaded.</summary>
    public SummaryStringReference? NameReference { get; }

    /// <summary>Gets the unresolved string reference; no S2QL resource is loaded.</summary>
    public SummaryStringReference? ShortNameReference { get; }

    /// <summary>Gets the unresolved string reference; no S2QL resource is loaded.</summary>
    public SummaryStringReference? DescriptionReference { get; }

    /// <summary>Gets every locale and string-file slot in wire order; S2QL handles remain unresolved.</summary>
    public SummaryLocalization Localization { get; }

    /// <summary>Gets every map entry, including its link and deltas, preserving order and duplicates.</summary>
    public IReadOnlyList<SummaryValue> Maps { get; }

    /// <summary>Gets every tag, including unknown FourCC values, preserving order and duplicates.</summary>
    public IReadOnlyList<SummaryValue> Tags { get; }

    /// <summary>Gets every definition handle, preserving order and duplicates.</summary>
    public IReadOnlyList<SummaryValue> DefinitionHandles { get; }

    /// <summary>Gets every visual file reference, preserving order and duplicates.</summary>
    public IReadOnlyList<SummaryValue> VisualFiles { get; }

    /// <summary>Gets the complete stored configuration without inferring gameplay semantics.</summary>
    public SummaryValue? TournamentConfiguration { get; }

    /// <summary>Gets the complete stored configuration without inferring gameplay semantics.</summary>
    public SummaryValue? AlliedCommanderSettings { get; }
}
