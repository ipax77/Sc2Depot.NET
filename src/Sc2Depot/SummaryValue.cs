using System.Buffers.Binary;
using System.Numerics;
using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>A four-byte code, preserving byte order and all NUL or non-ASCII bytes.</summary>
/// <param name="Value">The unsigned big-endian representation.</param>
public readonly record struct FourCC(uint Value)
{
    /// <summary>Returns all four bytes as Latin-1 characters, including NULs, without trimming.</summary>
    /// <returns>A four-character string.</returns>
    public override string ToString() => string.Create(4, Value, static (text, value) =>
    {
        for (int index = 0; index < 4; index++)
        {
            text[index] = (char)((value >> ((3 - index) * 8)) & 255);
        }
    });
}

/// <summary>An enum's original numeric value and optional first matching schema name.</summary>
/// <param name="Value">The value without narrowing or substituting unknown values.</param>
/// <param name="Name">The schema name, or null when unknown.</param>
public sealed record SummaryEnumValue(BigInteger Value, string? Name);

/// <summary>A choice's original variant tag and optional schema name.</summary>
/// <param name="Tag">The variant tag.</param>
/// <param name="Name">The schema name, or null when unknown.</param>
public sealed record SummaryVariant(BigInteger Tag, string? Name);

/// <summary>A present struct field, including fields unknown to the pinned schema.</summary>
/// <param name="Tag">The original numeric field tag.</param>
/// <param name="Name">The schema field name, or null for unknown fields.</param>
/// <param name="Value">The field's lossless value.</param>
public sealed record SummaryField(BigInteger Tag, string? Name, SummaryValue Value);

/// <summary>
/// A read-only view of a decoded BSN value. Inapplicable scalar/child properties
/// return null. Byte views belong to the parsed document and must not be modified.
/// The historical Summary prefix also applies when this view is used by map headers, map information and matchmaker headers.
/// </summary>
public sealed class SummaryValue
{
    private readonly BsnNode node;

    internal SummaryValue(BsnNode node) => this.node = node;

    /// <summary>Gets the concrete schema type name, or null for unnamed/unknown types.</summary>
    public string? TypeName => node.Type?.Name;

    /// <summary>Gets the schema kind name, or null for generic unknown values.</summary>
    public string? TypeKind => node.Type?.Kind.ToString();

    /// <summary>Gets the BSN wire tag (0–9), or -1 for a schema-defined zero-byte Null.</summary>
    public int WireTag => (int)node.Tag;

    /// <summary>Gets the inclusive byte offset in the decoded payload (plain file for S2MH/S2MI/S2QH, inflated for S2GS).</summary>
    public int Offset => node.Offset;

    /// <summary>Gets the exclusive byte offset in the decoded payload (plain file for S2MH/S2MI/S2QH, inflated for S2GS).</summary>
    public int End => node.End;

    /// <summary>Gets the exact encoded bytes, preserving unknown values and noncanonical encodings.</summary>
    public ReadOnlyMemory<byte> WireBytes => node.WireBytes;

    /// <summary>Gets an integer or enum's original number without narrowing.</summary>
    public BigInteger? Number => node.Value switch
    {
        BigInteger number => number,
        BsnEnumValue enumeration => enumeration.Number,
        _ => null,
    };

    /// <summary>Gets an enum's number/name pair, including unknown numeric values.</summary>
    public SummaryEnumValue? Enum => node.Value is BsnEnumValue value ? new(value.Number, value.Name) : null;

    /// <summary>Gets a typed Boolean, or null for absent or non-Boolean values.</summary>
    public bool? Boolean => node.Type?.Kind == BsnKind.Bool ? (byte)node.Value! != 0 : null;

    /// <summary>Gets the raw byte of a Boolean or generic byte node.</summary>
    public byte? Byte => node.Value is byte value ? value : null;

    /// <summary>Gets blob/string/FourCC/fixed-width/bit-array data bytes, without text conversion.</summary>
    public ReadOnlyMemory<byte>? Bytes => node.Value switch
    {
        ReadOnlyMemory<byte> bytes => bytes,
        BsnBits bits => bits.Bytes,
        _ => null,
    };

    /// <summary>Gets a typed FourCC; NUL and non-ASCII bytes are retained.</summary>
    public FourCC? FourCC => node.Type?.Kind == BsnKind.FourCC
        ? new(BinaryPrimitives.ReadUInt32BigEndian(((ReadOnlyMemory<byte>)node.Value!).Span)) : null;

    /// <summary>Gets the bit count of a bit array; unused padding remains in <see cref="Bytes"/>.</summary>
    public int? BitCount => node.Value is BsnBits bits ? bits.Count : null;

    /// <summary>Gets a Real32 or Real64 value; exact IEEE bits remain in <see cref="WireBytes"/>.</summary>
    public double? FloatingPoint => node.Value switch { float value => value, double value => value, _ => null };

    /// <summary>Gets a choice's tag/name pair, including unknown variants.</summary>
    public SummaryVariant? Variant => node.Value is BsnChoiceValue choice ? new(choice.Tag, choice.Name) : null;

    /// <summary>Gets the child of a choice or present Optional; an absent Optional has no child.</summary>
    public SummaryValue? Child => node.Value switch
    {
        BsnChoiceValue choice => new(choice.Value),
        BsnNode child => new(child),
        _ => null,
    };

    /// <summary>Gets array elements in wire order, or null for a non-array. Access creates lightweight views.</summary>
    public IReadOnlyList<SummaryValue>? Items => node.Value is BsnNode[] items
        ? Array.AsReadOnly(Array.ConvertAll(items, item => new SummaryValue(item))) : null;

    /// <summary>Gets present struct fields in wire order, or null for a non-struct. Access creates views.</summary>
    public IReadOnlyList<SummaryField>? Fields => node.Value is BsnStructValue value
        ? Array.AsReadOnly(Array.ConvertAll(value.Fields, member => new SummaryField(member.Tag, member.Name, new(member.Value)))) : null;

    /// <summary>Gets absent schema field names; client defaults are unresolved and are not invented.</summary>
    public IReadOnlyList<string> MissingFields => node.Value is BsnStructValue value
        ? Array.AsReadOnly(Array.ConvertAll(value.MissingFields, member => member.Field.Name)) : Array.Empty<string>();

    /// <summary>Finds a present field by its exact schema name; missing fields return null.</summary>
    /// <param name="name">The case-sensitive schema field name.</param>
    /// <returns>The field value, or null when absent or this is not a struct.</returns>
    public SummaryValue? GetField(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (node.Value is BsnStructValue value)
        {
            foreach (BsnFieldValue field in value.Fields)
            {
                if (string.Equals(field.Name, name, StringComparison.Ordinal))
                {
                    return new(field.Value);
                }
            }
        }

        return null;
    }
}
