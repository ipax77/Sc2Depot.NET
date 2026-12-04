using System.Numerics;
using System.Text;
using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>Map information with typed metadata, the complete BSN tree, and every original input byte.</summary>
public sealed class MapInfo
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal MapInfo(BsnNode root, ReadOnlyMemory<byte> input)
    {
        Raw = new(root);
        InputBytes = input;
        SummaryValue? metadata = Raw.GetField("InfoBase");
        SummaryValue? handle = metadata?.GetField("m_handle");
        Id = handle?.GetField("m_id")?.Number;
        Version = handle?.GetField("m_version")?.Number;
        HeaderHandle = metadata?.GetField("m_headerCacheHandle") is SummaryValue header ? new(header) : null;
        NameBytes = metadata?.GetField("m_name")?.Bytes;
        if (NameBytes is ReadOnlyMemory<byte> name)
        {
            try
            {
                Name = StrictUtf8.GetString(name.Span);
            }
            catch (DecoderFallbackException)
            {
                // Preserve invalid UTF-8 bytes without inventing replacement characters.
            }
        }

        MapSize = metadata?.GetField("m_mapSize")?.Number;
        UploadTime = metadata?.GetField("m_uploadTime")?.Number;
        CreatedTime = metadata?.GetField("m_createdTime")?.Number;
        LastPublishTime = metadata?.GetField("m_lastPublishTime")?.Number;
        FirstPublicPublishTime = metadata?.GetField("m_firstPublicPublishTime")?.Child?.Number;
        MainLocale = metadata?.GetField("m_mainLocale")?.Child?.FourCC;
        IsMod = metadata?.GetField("m_isMod")?.Boolean;
        IsMelee = metadata?.GetField("m_isMelee")?.Boolean;
        IsExtensionMod = metadata?.GetField("m_isExtensionMod")?.Boolean;
        IsLatestVersion = metadata?.GetField("m_isLatestVersion")?.Boolean;
        IsPrivate = metadata?.GetField("m_isPrivate")?.Boolean;
        IsLocked = metadata?.GetField("m_isLocked")?.Boolean;
        AuthorToonName = metadata?.GetField("m_authorToonName");
        AuthorToonHandle = metadata?.GetField("m_authorToonHandle");
        ProfileRecordAddress = metadata?.GetField("m_profileRecordAddress");
        Labels = metadata?.GetField("m_labels")?.Items ?? Array.Empty<SummaryValue>();
        ClusterParent = metadata?.GetField("m_clusterParent")?.Child;
        ClusterChildren = metadata?.GetField("m_clusterChildren")?.Items ?? Array.Empty<SummaryValue>();
    }

    /// <summary>Gets the complete root, including unknown fields, missing fields and original wire bytes.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets all owned input bytes, including any explicitly accepted legacy suffix. Do not modify these views.</summary>
    public ReadOnlyMemory<byte> InputBytes { get; }

    /// <summary>Gets the bytes consumed by the BSN root, excluding any accepted legacy suffix.</summary>
    public int ConsumedBytes => Raw.End;

    /// <summary>Gets the uninterpreted legacy suffix (empty unless explicitly accepted); it is not part of the BSN root.</summary>
    public ReadOnlyMemory<byte> TrailingBytes => InputBytes[ConsumedBytes..];

    /// <summary>Gets the original map identifier, or null when absent.</summary>
    public BigInteger? Id { get; }

    /// <summary>Gets the original packed map version without interpreting it as a client build.</summary>
    public BigInteger? Version { get; }

    /// <summary>Gets the header depot reference, retaining malformed and zero handles; no resource is fetched.</summary>
    public DepotCacheHandle? HeaderHandle { get; }

    /// <summary>Gets the embedded map name as valid UTF-8, or null when missing/invalid; no localization is performed.</summary>
    public string? Name { get; }

    /// <summary>Gets the original name bytes, including invalid UTF-8 in lenient mode.</summary>
    public ReadOnlyMemory<byte>? NameBytes { get; }

    /// <summary>Gets the raw map-size value without narrowing or assigning units.</summary>
    public BigInteger? MapSize { get; }

    /// <summary>Gets the raw upload clock; no epoch or timezone conversion is performed.</summary>
    public BigInteger? UploadTime { get; }

    /// <summary>Gets the raw creation clock, preserving zero and missing values distinctly.</summary>
    public BigInteger? CreatedTime { get; }

    /// <summary>Gets the raw last-publication clock.</summary>
    public BigInteger? LastPublishTime { get; }

    /// <summary>Gets the raw first-public-publication clock, or null when absent or explicitly unset.</summary>
    public BigInteger? FirstPublicPublishTime { get; }

    /// <summary>Gets the optional main locale's original four bytes without trimming or selecting a locale.</summary>
    public FourCC? MainLocale { get; }

    /// <summary>Gets the stored mod flag, or null when absent.</summary>
    public bool? IsMod { get; }

    /// <summary>Gets the stored melee flag without inferring game mode, or null when absent.</summary>
    public bool? IsMelee { get; }

    /// <summary>Gets the stored extension-mod flag, or null when absent.</summary>
    public bool? IsExtensionMod { get; }

    /// <summary>Gets the stored latest-version flag without checking a remote version.</summary>
    public bool? IsLatestVersion { get; }

    /// <summary>Gets the stored private flag, or null when absent.</summary>
    public bool? IsPrivate { get; }

    /// <summary>Gets the stored locked flag, or null when absent.</summary>
    public bool? IsLocked { get; }

    /// <summary>Gets the complete author toon-name structure without resolving an identity.</summary>
    public SummaryValue? AuthorToonName { get; }

    /// <summary>Gets the complete author toon-handle structure without resolving an identity.</summary>
    public SummaryValue? AuthorToonHandle { get; }

    /// <summary>Gets the complete stored profile record address.</summary>
    public SummaryValue? ProfileRecordAddress { get; }

    /// <summary>Gets every original label in order, preserving duplicates and unknown codes.</summary>
    public IReadOnlyList<SummaryValue> Labels { get; }

    /// <summary>Gets the optional cluster-parent value without resolving its map.</summary>
    public SummaryValue? ClusterParent { get; }

    /// <summary>Gets every cluster-child value in order, preserving duplicates.</summary>
    public IReadOnlyList<SummaryValue> ClusterChildren { get; }
}
