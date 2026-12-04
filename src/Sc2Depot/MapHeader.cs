using System.Numerics;
using System.Text;
using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>A map header with typed metadata and a complete lossless BSN tree.</summary>
public sealed class MapHeader
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal MapHeader(BsnNode root)
    {
        Raw = new(root);
        SummaryValue? metadata = Raw.GetField("m_bnet");
        SummaryValue? handle = metadata?.GetField("m_handle");
        Id = handle?.GetField("m_id")?.Number;
        Version = handle?.GetField("m_version")?.Number;
        MapNamespace = metadata?.GetField("m_mapNamespace")?.Number;
        FileNameBytes = metadata?.GetField("m_name")?.Bytes;
        if (FileNameBytes is ReadOnlyMemory<byte> name)
        {
            try
            {
                FileName = StrictUtf8.GetString(name.Span);
            }
            catch (DecoderFallbackException)
            {
                // Lenient decoding preserves invalid text bytes without inventing replacement characters.
            }
        }

        ArchiveHandle = metadata?.GetField("m_archiveCacheHandle") is SummaryValue archive ? new(archive) : null;
        WorkingSet = metadata?.GetField("m_workingSet");
        NameReference = WorkingSet?.GetField("m_name") is SummaryValue title ? new(title) : null;
        DescriptionReference = WorkingSet?.GetField("m_description") is SummaryValue description ? new(description) : null;
        Localization = new(metadata);
        WorkingSetLocalization = new(WorkingSet);
        SummaryValue? size = metadata?.GetField("m_size")?.Child;
        Width = size?.GetField("m_horizontal")?.Number;
        Height = size?.GetField("m_vertical")?.Number;
        DefaultVariantIndex = metadata?.GetField("m_defaultVariantIndex")?.Number;
        Variants = metadata?.GetField("m_variants")?.Items ?? Array.Empty<SummaryValue>();
        Dependencies = metadata?.GetField("m_extraDependencies")?.Items ?? Array.Empty<SummaryValue>();
        AttributeDefinitions = metadata?.GetField("m_definitions")?.Items ?? Array.Empty<SummaryValue>();
        ResultDefinitions = metadata?.GetField("m_resultDefinitions")?.Items ?? Array.Empty<SummaryValue>();
    }

    /// <summary>Gets the entire root, including game data, unknown fields, missing fields, and original bytes.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the exact consumed file size. Raw node offsets are relative to the plain-BSN input.</summary>
    public int ConsumedBytes => Raw.End;

    /// <summary>Gets the original map identifier, or null when absent.</summary>
    public BigInteger? Id { get; }

    /// <summary>Gets the original packed map version without narrowing or interpreting it as a client build.</summary>
    public BigInteger? Version { get; }

    /// <summary>Gets the original map namespace, or null when absent.</summary>
    public BigInteger? MapNamespace { get; }

    /// <summary>Gets the embedded filename as valid UTF-8, or null when missing/invalid. This is not a localized title.</summary>
    public string? FileName { get; }

    /// <summary>Gets the original filename bytes, including invalid UTF-8 in lenient mode.</summary>
    public ReadOnlyMemory<byte>? FileNameBytes { get; }

    /// <summary>Gets the original archive reference, including malformed handle bytes; no file is fetched.</summary>
    public DepotCacheHandle? ArchiveHandle { get; }

    /// <summary>Gets the original working set, including attributes, visuals and its separate locale table.</summary>
    public SummaryValue? WorkingSet { get; }

    /// <summary>Gets the unresolved working-set name reference.</summary>
    public SummaryStringReference? NameReference { get; }

    /// <summary>Gets the unresolved working-set description reference.</summary>
    public SummaryStringReference? DescriptionReference { get; }

    /// <summary>Gets the header's locale table, preserving every file slot without merging it with the working set.</summary>
    public SummaryLocalization Localization { get; }

    /// <summary>Gets the working set's separate locale table for its name and description references.</summary>
    public SummaryLocalization WorkingSetLocalization { get; }

    /// <summary>Gets the raw horizontal map dimension, or null when absent; no units are inferred.</summary>
    public BigInteger? Width { get; }

    /// <summary>Gets the raw vertical map dimension, or null when absent; no units are inferred.</summary>
    public BigInteger? Height { get; }

    /// <summary>Gets the original default variant index without clamping it to the variant list.</summary>
    public BigInteger? DefaultVariantIndex { get; }

    /// <summary>Gets every complete variant in original order, including attributes and unknown values.</summary>
    public IReadOnlyList<SummaryValue> Variants { get; }

    /// <summary>Gets every extra dependency in original order; IDs and versions remain in the raw structures.</summary>
    public IReadOnlyList<SummaryValue> Dependencies { get; }

    /// <summary>Gets all attribute definitions in original order without deduplication.</summary>
    public IReadOnlyList<SummaryValue> AttributeDefinitions { get; }

    /// <summary>Gets all result definitions in original order without deduplication or semantic inference.</summary>
    public IReadOnlyList<SummaryValue> ResultDefinitions { get; }
}
