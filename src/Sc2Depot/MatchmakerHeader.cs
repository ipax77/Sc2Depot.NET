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

    /// <summary>Gets every locale and string-file slot in wire order, available for explicit S2QL resolution.</summary>
    public SummaryLocalization Localization { get; }

    /// <summary>Resolves the queue's name, short name and description using caller-loaded S2QL tables.</summary>
    /// <param name="localeOrder">Exact locale FourCCs in fallback order; enumerated once.</param>
    /// <param name="resolver">Returns a table for a valid nonzero S2QL handle, or null when unavailable.</param>
    /// <returns>Strings with original references and source slots; absent references remain null.</returns>
    /// <remarks>No I/O or caching occurs. Resolution follows <see cref="SummaryLocalization.ResolveS2ql"/>.</remarks>
    public MatchmakerHeaderStrings ResolveStrings(IEnumerable<FourCC> localeOrder, Func<SummaryStringFile, S2qlStringTable?> resolver)
    {
        ArgumentNullException.ThrowIfNull(localeOrder);
        ArgumentNullException.ThrowIfNull(resolver);
        FourCC[] order = localeOrder.ToArray();
        return new(
            NameReference is null ? null : Localization.ResolveS2ql(NameReference, order, resolver),
            ShortNameReference is null ? null : Localization.ResolveS2ql(ShortNameReference, order, resolver),
            DescriptionReference is null ? null : Localization.ResolveS2ql(DescriptionReference, order, resolver));
    }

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

/// <summary>Queue strings with explicit provenance and unresolved references preserved.</summary>
/// <param name="Name">Name resolution, or null if the header has no name reference.</param>
/// <param name="ShortName">Short-name resolution, or null if the header has no short-name reference.</param>
/// <param name="Description">Description resolution, or null if the header has no description reference.</param>
public sealed record MatchmakerHeaderStrings(SummaryLocalizedString? Name, SummaryLocalizedString? ShortName,
    SummaryLocalizedString? Description);
