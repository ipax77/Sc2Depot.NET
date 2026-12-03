using System.Collections.Frozen;
using System.Numerics;

namespace Sc2GameSummary.Bsn;

internal enum BsnKind
{
    Array, BitArray, Blob, Bool, Choice, Enum, FourCC, Int, Null, Optional,
    Real32, Real64, String, AsciiString, Struct, DynArray,
}

internal enum BsnWireTag
{
    Null = -1,
    Array = 0, BitArray = 1, Blob = 2, Choice = 3, Optional = 4,
    Struct = 5, Byte = 6, Bytes4 = 7, Bytes8 = 8, Integer = 9,
}

internal sealed record BsnBounds(BigInteger Minimum, BigInteger Maximum);

internal sealed record BsnMember(BigInteger Tag, string Name, int TypeId);

internal sealed record BsnType(
    int Id, string? Name, BsnKind Kind, int? InnerTypeId, BsnBounds? Bounds,
    FrozenDictionary<BigInteger, BsnMember> Members,
    FrozenDictionary<BigInteger, string> EnumNames);

// Bytes and WireBytes borrow the input memory. Scalar interpretation never
// discards the original representation (including NaNs and non-minimal vints).
internal sealed record BsnNode(
    BsnWireTag Tag, BsnType? Type, int Offset, int End,
    ReadOnlyMemory<byte> WireBytes, object? Value);

internal sealed record BsnBits(int Count, ReadOnlyMemory<byte> Bytes);

internal sealed record BsnEnumValue(BigInteger Number, string? Name);

internal sealed record BsnChoiceValue(BigInteger Tag, string? Name, BsnNode Value);

internal sealed record BsnFieldValue(BigInteger Tag, string? Name, BsnNode Value);

internal readonly record struct BsnFieldKey(int StructTypeId, BigInteger Tag);

internal sealed record BsnMissingField(BsnMember Field, BsnNode? DefaultValue);

internal sealed record BsnStructValue(BsnFieldValue[] Fields, BsnMissingField[] MissingFields);
