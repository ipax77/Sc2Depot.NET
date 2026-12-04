using System.Buffers.Binary;
using System.Numerics;

namespace Sc2Depot;

/// <summary>Original locale/file tables with explicit, caller-controlled string resolution.</summary>
public sealed class SummaryLocalization
{
    internal SummaryLocalization(SummaryValue? workingSet)
    {
        Locales = Array.AsReadOnly((workingSet?.GetField("m_locales")?.Items ?? [])
            .Select((raw, index) => new SummaryLocale(index, raw)).ToArray());
    }

    /// <summary>Gets every locale entry in wire order, including duplicates and incomplete entries.</summary>
    public IReadOnlyList<SummaryLocale> Locales { get; }

    /// <summary>Resolves an ID in caller-selected locale order, retaining the reference when unavailable.</summary>
    /// <param name="reference">The original reference.</param>
    /// <param name="localeOrder">Exact FourCCs in fallback order; no implicit locale is added.</param>
    /// <param name="resolver">Returns a caller-loaded table for a valid nonzero S2ML handle, or null if unavailable.</param>
    /// <returns>The text and its source, or an unresolved result with the original reference.</returns>
    /// <remarks>
    /// Missing IDs also fall through to later locales. Duplicate locale entries are tried in wire order.
    /// No I/O, cache, hash verification, or XML-region validation is performed here. Resolver exceptions propagate.
    /// </remarks>
    public SummaryLocalizedString Resolve(SummaryStringReference reference, IEnumerable<FourCC> localeOrder,
        Func<SummaryStringFile, S2mlStringTable?> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        return ResolveCore(reference, localeOrder, new FourCC(0x73326D6C), file => resolver(file)?.Entries);
    }

    /// <summary>Resolves an S2QL reference in explicit locale order, preserving unresolved references and source slots.</summary>
    /// <param name="reference">The original reference.</param>
    /// <param name="localeOrder">Exact FourCCs in fallback order; no implicit locale is added.</param>
    /// <param name="resolver">Returns a caller-loaded table for a valid nonzero S2QL handle, or null if unavailable.</param>
    /// <returns>Resolved text and provenance, or the unchanged unresolved reference.</returns>
    /// <remarks>
    /// Missing IDs fall through; duplicate locales retain wire order. Empty text is resolved.
    /// No I/O, cache, hash verification or XML-locale validation occurs. Resolver exceptions propagate.
    /// S2ML and other handle usages are skipped without invoking the resolver.
    /// </remarks>
    public SummaryLocalizedString ResolveS2ql(SummaryStringReference reference, IEnumerable<FourCC> localeOrder,
        Func<SummaryStringFile, S2qlStringTable?> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        return ResolveCore(reference, localeOrder, new FourCC(0x7332716C), file => resolver(file)?.Entries);
    }

    private SummaryLocalizedString ResolveCore(SummaryStringReference reference, IEnumerable<FourCC> localeOrder,
        FourCC usage, Func<SummaryStringFile, IReadOnlyDictionary<BigInteger, string>?> resolver)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(localeOrder);
        ArgumentNullException.ThrowIfNull(resolver);
        if (reference.FileIndex is not BigInteger index || index < 0 || index > int.MaxValue || reference.Id is not BigInteger id)
        {
            return new(reference, null, null, null);
        }

        foreach (FourCC code in localeOrder)
        {
            foreach (SummaryLocale locale in Locales.Where(locale => locale.Code == code))
            {
                if (index >= locale.Files.Count)
                {
                    continue;
                }

                SummaryStringFile file = locale.Files[(int)index];
                if (file.IsZero || file.Usage != usage || file.Sha256 is null)
                {
                    continue;
                }

                IReadOnlyDictionary<BigInteger, string>? table = resolver(file);
                if (table is not null && table.TryGetValue(id, out string? text))
                {
                    return new(reference, text, locale, file);
                }
            }
        }

        return new(reference, null, null, null);
    }
}

/// <summary>A locale table entry preserving its original index and file slots.</summary>
public sealed class SummaryLocale
{
    internal SummaryLocale(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        Code = raw.GetField("m_locale")?.FourCC;
        Files = Array.AsReadOnly((raw.GetField("m_stringFileTable")?.Items ?? [])
            .Select((file, slot) => new SummaryStringFile(slot, file)).ToArray());
    }

    /// <summary>Gets the original locale-list position.</summary>
    public int Index { get; }

    /// <summary>Gets the raw locale structure.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the exact locale FourCC, or null when absent.</summary>
    public FourCC? Code { get; }

    /// <summary>Gets every original file slot, including zero and malformed handles.</summary>
    public IReadOnlyList<SummaryStringFile> Files { get; }
}

/// <summary>A string-file slot and its raw cache handle; malformed handles remain available.</summary>
public sealed class SummaryStringFile
{
    internal SummaryStringFile(int index, SummaryValue raw)
    {
        Index = index;
        Raw = raw;
        HandleBytes = raw.Bytes;
        if (HandleBytes is ReadOnlyMemory<byte> bytes && bytes.Length == 40)
        {
            Usage = new(BinaryPrimitives.ReadUInt32BigEndian(bytes.Span));
            Region = new(BinaryPrimitives.ReadUInt32BigEndian(bytes.Span[4..]));
            Sha256 = Convert.ToHexStringLower(bytes.Span[8..]);
            IsZero = bytes.Span[8..].IndexOfAnyExcept((byte)0) < 0;
        }
    }

    /// <summary>Gets the original zero-based file-table position.</summary>
    public int Index { get; }

    /// <summary>Gets the original handle node.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets original handle bytes, including malformed lengths.</summary>
    public ReadOnlyMemory<byte>? HandleBytes { get; }

    /// <summary>Gets the untrimmed usage code, or null for a malformed handle.</summary>
    public FourCC? Usage { get; }

    /// <summary>Gets the untrimmed depot region code, or null for a malformed handle.</summary>
    public FourCC? Region { get; }

    /// <summary>Gets the lowercase content hash, or null for a malformed handle.</summary>
    public string? Sha256 { get; }

    /// <summary>Gets whether a well-formed handle has an all-zero hash, indicating no file.</summary>
    public bool IsZero { get; }
}

/// <summary>A resolved string with provenance, or an unresolved reference with null text/source.</summary>
/// <param name="Reference">The unchanged original reference.</param>
/// <param name="Text">Resolved text, including an empty string, or null when unresolved.</param>
/// <param name="Locale">The matching source locale entry, or null.</param>
/// <param name="File">The matching original file slot, or null.</param>
public sealed record SummaryLocalizedString(SummaryStringReference Reference, string? Text, SummaryLocale? Locale, SummaryStringFile? File);
