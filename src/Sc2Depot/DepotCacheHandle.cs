using System.Buffers.Binary;

namespace Sc2Depot;

/// <summary>A depot cache reference preserving raw bytes, including unknown usage/region codes and malformed lengths.</summary>
public sealed class DepotCacheHandle
{
    internal DepotCacheHandle(SummaryValue raw)
    {
        Raw = raw;
        Bytes = raw.Bytes;
        if (Bytes is ReadOnlyMemory<byte> bytes && bytes.Length == 40)
        {
            Usage = new(BinaryPrimitives.ReadUInt32BigEndian(bytes.Span));
            Region = new(BinaryPrimitives.ReadUInt32BigEndian(bytes.Span[4..]));
            Sha256 = Convert.ToHexStringLower(bytes.Span[8..]);
            IsZero = bytes.Span[8..].IndexOfAnyExcept((byte)0) < 0;
        }
    }

    /// <summary>Gets the complete original handle node.</summary>
    public SummaryValue Raw { get; }

    /// <summary>Gets the original handle bytes, including malformed lengths.</summary>
    public ReadOnlyMemory<byte>? Bytes { get; }

    /// <summary>Gets the untrimmed usage code, or null unless the handle has exactly 40 bytes.</summary>
    public FourCC? Usage { get; }

    /// <summary>Gets the untrimmed region code, or null unless the handle has exactly 40 bytes.</summary>
    public FourCC? Region { get; }

    /// <summary>Gets the lowercase SHA-256, or null unless the handle has exactly 40 bytes.</summary>
    public string? Sha256 { get; }

    /// <summary>Gets whether a well-formed handle has an all-zero hash, indicating no file.</summary>
    public bool IsZero { get; }
}
