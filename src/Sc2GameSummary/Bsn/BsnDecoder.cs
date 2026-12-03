using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Numerics;
using System.Text;

namespace Sc2GameSummary.Bsn;

// One decoder owns a cursor and cumulative work budget for a sequence of values.
// Its input must remain unchanged while any returned nodes are in use.
internal sealed class BsnDecoder
{
    private readonly BsnSchema schema;
    private readonly ReadOnlyMemory<byte> input;
    private readonly BsnDecoderLimits limits;
    private readonly bool strictSchemaBounds;
    private readonly FrozenDictionary<BsnFieldKey, BsnNode> fieldDefaults;
    private int nodes;

    internal BsnDecoder(BsnSchema schema, ReadOnlyMemory<byte> input,
        BsnDecoderLimits? limits = null, bool strictSchemaBounds = false,
        IReadOnlyDictionary<BsnFieldKey, BsnNode>? fieldDefaults = null)
    {
        ArgumentNullException.ThrowIfNull(schema);
        this.schema = schema;
        this.input = input;
        this.limits = limits ?? new();
        this.limits.Validate();
        this.strictSchemaBounds = strictSchemaBounds;
        this.fieldDefaults = fieldDefaults?.ToFrozenDictionary() ?? FrozenDictionary<BsnFieldKey, BsnNode>.Empty;
        if (input.Length > this.limits.MaxInputBytes)
        {
            throw Error("Input exceeds the byte limit.");
        }

        foreach (KeyValuePair<BsnFieldKey, BsnNode> entry in this.fieldDefaults)
        {
            BsnType type = schema.Resolve(entry.Key.StructTypeId);
            if (type.Id != entry.Key.StructTypeId || type.Kind != BsnKind.Struct
                || !type.Members.TryGetValue(entry.Key.Tag, out BsnMember? member)
                || entry.Value is null || !ReferenceEquals(entry.Value.Type, schema.Resolve(member.TypeId)))
            {
                throw new ArgumentException("Defaults must identify concrete struct fields and use nodes from the same schema and field type.", nameof(fieldDefaults));
            }
        }
    }

    internal int Position { get; private set; }

    internal BsnNode ReadValue(int typeId) => ReadNode(schema.Resolve(typeId), 0);

    internal BsnNode ReadRawValue() => ReadNode(null, 0);

    private BsnNode ReadNode(BsnType? type, int depth)
    {
        if (depth > limits.MaxDepth)
        {
            throw Error("Nesting exceeds the depth limit.");
        }

        ChargeNode();
        int offset = Position;
        if (type?.Kind == BsnKind.Null)
        {
            return new(BsnWireTag.Null, type, offset, offset, ReadOnlyMemory<byte>.Empty, null);
        }

        BsnWireTag tag = (BsnWireTag)ReadByte();
        if (tag is < BsnWireTag.Array or > BsnWireTag.Integer)
        {
            throw Error($"Unknown wire tag {(int)tag}.");
        }

        if (type is not null && tag != ExpectedTag(type.Kind))
        {
            throw Error($"Wire tag {tag} does not match schema type {type.Id} ({type.Kind}).");
        }

        object? value = tag switch
        {
            BsnWireTag.Array => ReadArray(type, depth),
            BsnWireTag.BitArray => ReadBits(type),
            BsnWireTag.Blob => ReadBlob(type),
            BsnWireTag.Choice => ReadChoice(type, depth),
            BsnWireTag.Optional => ReadOptional(type, depth),
            BsnWireTag.Struct => ReadStruct(type, depth),
            BsnWireTag.Byte => ReadBoolean(type),
            BsnWireTag.Bytes4 => ReadFixed(type, 4),
            BsnWireTag.Bytes8 => ReadFixed(type, 8),
            BsnWireTag.Integer => ReadInteger(type),
            _ => throw Error("Unsupported wire tag."),
        };
        return new(tag, type, offset, Position, input.Slice(offset, Position - offset), value);
    }

    private BsnNode[] ReadArray(BsnType? type, int depth)
    {
        int count = ReadCount(limits.MaxCollectionLength);
        CheckBounds(type, count);
        EnsureNodeCapacity(count);
        BsnNode[] values = new BsnNode[count];
        BsnType? element = type?.InnerTypeId is int id ? schema.Resolve(id) : null;
        for (int index = 0; index < count; index++)
        {
            values[index] = ReadNode(element, depth + 1);
        }

        return values;
    }

    private BsnBits ReadBits(BsnType? type)
    {
        int count = ReadCount(int.MaxValue);
        CheckBounds(type, count);
        int byteCount = (int)((count + 7L) / 8);
        return new(count, ReadBlobBytes(byteCount));
    }

    private ReadOnlyMemory<byte> ReadBlob(BsnType? type)
    {
        int count = ReadCount(limits.MaxBlobBytes);
        ReadOnlyMemory<byte> bytes = ReadBlobBytes(count);
        if (strictSchemaBounds && type?.Kind == BsnKind.String)
        {
            ReadOnlySpan<byte> remaining = bytes.Span;
            int characters = 0;
            while (!remaining.IsEmpty)
            {
                if (Rune.DecodeFromUtf8(remaining, out _, out int consumed) != OperationStatus.Done)
                {
                    throw Error("String is not valid UTF-8 in strict schema mode.");
                }

                characters++;
                remaining = remaining[consumed..];
            }

            CheckBounds(type, characters);
        }
        else
        {
            CheckBounds(type, count);
            if (strictSchemaBounds && type?.Kind == BsnKind.AsciiString && bytes.Span.ContainsAnyInRange((byte)128, byte.MaxValue))
            {
                throw Error("AsciiString contains a non-ASCII byte in strict schema mode.");
            }
        }

        return bytes;
    }

    private BsnChoiceValue ReadChoice(BsnType? type, int depth)
    {
        BigInteger tag = ReadVarint(unsigned: false);
        CheckBounds(type, tag);
        BsnMember? member = null;
        type?.Members.TryGetValue(tag, out member);
        return new(tag, member?.Name, ReadNode(member is null ? null : schema.Resolve(member.TypeId), depth + 1));
    }

    private BsnNode? ReadOptional(BsnType? type, int depth)
    {
        byte present = ReadByte();
        if (present > 1)
        {
            throw Error("Optional presence must be zero or one.");
        }

        return present == 0 ? null : ReadNode(type?.InnerTypeId is int id ? schema.Resolve(id) : null, depth + 1);
    }

    private BsnStructValue ReadStruct(BsnType? type, int depth)
    {
        int count = ReadCount(limits.MaxCollectionLength);
        EnsureNodeCapacity(count);
        BsnFieldValue[] fields = new BsnFieldValue[count];
        HashSet<BigInteger> present = [];
        BigInteger? previous = null;
        for (int index = 0; index < count; index++)
        {
            BigInteger tag = ReadVarint(unsigned: false);
            if (previous is BigInteger last && tag <= last)
            {
                throw Error("Struct field tags must be strictly ascending and unique.");
            }

            previous = tag;
            present.Add(tag);
            BsnMember? member = null;
            type?.Members.TryGetValue(tag, out member);
            fields[index] = new(tag, member?.Name, ReadNode(member is null ? null : schema.Resolve(member.TypeId), depth + 1));
        }

        List<BsnMissingField> missing = [];
        if (type is not null)
        {
            foreach (BsnMember member in type.Members.Values.OrderBy(member => member.Tag))
            {
                if (present.Contains(member.Tag))
                {
                    continue;
                }

                if (count + missing.Count >= limits.MaxCollectionLength)
                {
                    throw Error("Struct fields, including absent fields, exceed the collection limit.");
                }

                ChargeNode();
                fieldDefaults.TryGetValue(new(type.Id, member.Tag), out BsnNode? defaultValue);
                missing.Add(new(member, defaultValue));
            }
        }

        return new(fields, missing.ToArray());
    }

    private byte ReadBoolean(BsnType? type)
    {
        byte value = ReadByte();
        if (type is null)
        {
            return value;
        }

        if (value > 1)
        {
            throw Error("Bool must be zero or one.");
        }

        return value;
    }

    private object ReadFixed(BsnType? type, int count)
    {
        ReadOnlyMemory<byte> bytes = Take(count);
        if (type?.Kind == BsnKind.Real32)
        {
            return BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(bytes.Span));
        }

        if (type?.Kind == BsnKind.Real64)
        {
            return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(bytes.Span));
        }

        return bytes;
    }

    private object ReadInteger(BsnType? type)
    {
        BigInteger value = ReadVarint(unsigned: false);
        CheckBounds(type, value);
        if (type?.Kind == BsnKind.Enum)
        {
            type.EnumNames.TryGetValue(value, out string? name);
            return new BsnEnumValue(value, name);
        }

        return value;
    }

    private BigInteger ReadVarint(bool unsigned)
    {
        byte current = ReadByte();
        bool negative = (current & 1) != 0;
        if (unsigned && negative)
        {
            throw Error("Unsigned count or length has a sign bit (including negative zero).");
        }

        BigInteger magnitude = (current >> 1) & 63;
        int shift = 6;
        int count = 1;
        while ((current & 128) != 0)
        {
            if (count >= limits.MaxVarintBytes)
            {
                throw Error("Varint exceeds the encoded byte limit.");
            }

            current = ReadByte();
            magnitude |= (BigInteger)(current & 127) << shift;
            shift += 7;
            count++;
        }

        return negative ? -magnitude : magnitude;
    }

    private int ReadCount(int maximum)
    {
        BigInteger value = ReadVarint(unsigned: true);
        if (value > maximum)
        {
            throw Error("Count or length exceeds the resource limit.");
        }

        return (int)value;
    }

    private void CheckBounds(BsnType? type, BigInteger value)
    {
        if (strictSchemaBounds && type?.Bounds is BsnBounds bounds
            && (value < bounds.Minimum || value > bounds.Maximum))
        {
            throw Error($"Value {value} is outside schema bounds [{bounds.Minimum}, {bounds.Maximum}] for type {type.Id}.");
        }
    }

    private ReadOnlyMemory<byte> ReadBlobBytes(int count)
    {
        if (count > limits.MaxBlobBytes)
        {
            throw Error("Blob or bit-array storage exceeds the byte limit.");
        }

        return Take(count);
    }

    private ReadOnlyMemory<byte> Take(int count)
    {
        if (count > input.Length - Position)
        {
            throw Error("Value is truncated.");
        }

        ReadOnlyMemory<byte> bytes = input.Slice(Position, count);
        Position += count;
        return bytes;
    }

    private byte ReadByte() => Take(1).Span[0];

    private void ChargeNode()
    {
        EnsureNodeCapacity(1);
        nodes++;
    }

    private void EnsureNodeCapacity(int count)
    {
        if (count > limits.MaxNodes - nodes)
        {
            throw Error("Values and absent-field records exceed the node limit.");
        }
    }

    private InvalidDataException Error(string message) => new($"BSN offset {Position}: {message}");

    private static BsnWireTag ExpectedTag(BsnKind kind) => kind switch
    {
        BsnKind.Array => BsnWireTag.Array,
        BsnKind.BitArray => BsnWireTag.BitArray,
        BsnKind.Blob or BsnKind.String or BsnKind.AsciiString => BsnWireTag.Blob,
        BsnKind.Choice => BsnWireTag.Choice,
        BsnKind.Optional => BsnWireTag.Optional,
        BsnKind.Struct => BsnWireTag.Struct,
        BsnKind.Bool => BsnWireTag.Byte,
        BsnKind.FourCC or BsnKind.Real32 => BsnWireTag.Bytes4,
        BsnKind.Real64 => BsnWireTag.Bytes8,
        BsnKind.Int or BsnKind.Enum => BsnWireTag.Integer,
        _ => throw new InvalidDataException($"Schema kind {kind} has no wire tag."),
    };
}
