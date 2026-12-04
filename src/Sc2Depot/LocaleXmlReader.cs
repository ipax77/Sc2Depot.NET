using System.Collections.Frozen;
using System.Globalization;
using System.Numerics;
using System.Xml;

namespace Sc2Depot;

internal static class LocaleXmlReader
{
    internal static (string? Locale, FrozenDictionary<BigInteger, string> Entries) Parse(Stream source,
        int maximumCharacters, int maximumEntries, string format, string rootName, string localeAttribute)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException($"The {format} source must be readable.", nameof(source));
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
            if (reader.Name != rootName || reader.NamespaceURI.Length != 0)
            {
                throw new InvalidDataException($"{format} requires a {rootName} root element.");
            }

            string? locale = reader.GetAttribute(localeAttribute);
            bool empty = reader.IsEmptyElement;
            reader.ReadStartElement(rootName);
            Dictionary<BigInteger, string> entries = [];
            while (!empty && reader.MoveToContent() != XmlNodeType.EndElement)
            {
                if (reader.NodeType != XmlNodeType.Element || reader.Name != "e" || reader.NamespaceURI.Length != 0)
                {
                    throw new InvalidDataException($"{format} Locale may contain only text entries.");
                }

                string? idText = reader.GetAttribute("id");
                if (idText is null || !uint.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
                {
                    throw new InvalidDataException($"{format} entry requires an unsigned 32-bit decimal ID.");
                }

                if (entries.Count >= maximumEntries)
                {
                    throw new InvalidDataException($"{format} entry limit exceeded.");
                }

                string value = reader.ReadElementContentAsString();
                if (!entries.TryAdd(id, value))
                {
                    throw new InvalidDataException($"Duplicate {format} entry ID.");
                }
            }

            if (!empty)
            {
                reader.ReadEndElement();
            }

            if (reader.MoveToContent() != XmlNodeType.None)
            {
                throw new InvalidDataException($"Trailing {format} document content.");
            }

            return (locale, entries.ToFrozenDictionary());
        }
        catch (XmlException exception)
        {
            throw new InvalidDataException($"Invalid or oversized {format} XML.", exception);
        }
    }
}
