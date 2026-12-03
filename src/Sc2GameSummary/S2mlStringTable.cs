using System.Collections.Frozen;
using System.Globalization;
using System.Numerics;
using System.Xml;

namespace Sc2GameSummary;

/// <summary>An immutable, caller-loaded S2ML localization table.</summary>
public sealed class S2mlStringTable
{
    private S2mlStringTable(string? locale, Dictionary<BigInteger, string> entries)
    {
        Locale = locale;
        Entries = entries.ToFrozenDictionary();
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
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("The S2ML source must be readable.", nameof(source));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCharacters);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumEntries);
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            CloseInput = false,
            MaxCharactersInDocument = maximumCharacters,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        try
        {
            using XmlReader reader = XmlReader.Create(source, settings);
            reader.MoveToContent();
            if (reader.Name != "Locale" || reader.NamespaceURI.Length != 0)
            {
                throw new InvalidDataException("S2ML requires a Locale root element.");
            }

            string? locale = reader.GetAttribute("region");
            bool empty = reader.IsEmptyElement;
            reader.ReadStartElement("Locale");
            Dictionary<BigInteger, string> entries = [];
            while (!empty && reader.MoveToContent() != XmlNodeType.EndElement)
            {
                if (reader.NodeType != XmlNodeType.Element || reader.Name != "e" || reader.NamespaceURI.Length != 0)
                {
                    throw new InvalidDataException("S2ML Locale may contain only text entries.");
                }

                string? idText = reader.GetAttribute("id");
                if (idText is null || !uint.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
                {
                    throw new InvalidDataException("S2ML entry requires an unsigned 32-bit decimal ID.");
                }

                if (entries.Count >= maximumEntries)
                {
                    throw new InvalidDataException("S2ML entry limit exceeded.");
                }

                string value = reader.ReadElementContentAsString();
                if (!entries.TryAdd(id, value))
                {
                    throw new InvalidDataException("Duplicate S2ML entry ID.");
                }
            }

            if (!empty)
            {
                reader.ReadEndElement();
            }

            if (reader.MoveToContent() != XmlNodeType.None)
            {
                throw new InvalidDataException("Trailing S2ML document content.");
            }

            return new(locale, entries);
        }
        catch (XmlException exception)
        {
            throw new InvalidDataException("Invalid or oversized S2ML XML.", exception);
        }
    }
}
