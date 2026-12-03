using System.Collections.Frozen;
using System.Numerics;

namespace Sc2Depot;

/// <summary>An immutable, caller-loaded S2ML localization table.</summary>
public sealed class S2mlStringTable
{
    private S2mlStringTable(string? locale, FrozenDictionary<BigInteger, string> entries)
    {
        Locale = locale;
        Entries = entries;
    }

    /// <summary>Gets the XML region attribute, or null when absent.</summary>
    public string? Locale { get; }

    /// <summary>Gets strings by original ID, with XML entities decoded exactly once.</summary>
    public IReadOnlyDictionary<BigInteger, string> Entries { get; }

    /// <summary>Reads one bounded S2ML XML document, leaving the caller's stream open.</summary>
    /// <param name="source">Readable XML stream at its current position.</param>
    /// <param name="maximumCharacters">Positive XML character budget, including markup.</param>
    /// <param name="maximumEntries">Maximum number of entries; zero accepts only an empty table.</param>
    /// <returns>The immutable table. Empty strings remain valid resolved values.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentException">The source is unreadable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit is invalid.</exception>
    /// <exception cref="InvalidDataException">XML, IDs, duplicates, structure, or limits are invalid.</exception>
    /// <remarks>DTD and external entity resolution are prohibited. Source I/O exceptions propagate.</remarks>
    public static S2mlStringTable Parse(Stream source, int maximumCharacters = 4 * 1024 * 1024, int maximumEntries = 65536)
    {
        (string? locale, FrozenDictionary<BigInteger, string> entries) = LocaleXmlReader.Parse(source,
            maximumCharacters, maximumEntries, "S2ML", "Locale", "region");
        return new(locale, entries);
    }
}
