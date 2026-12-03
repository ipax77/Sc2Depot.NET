using System.Buffers.Binary;
using System.IO.Compression;

namespace Sc2GameSummary.Containers;

// This low-level contract stays internal until the typed parsing API is designed.
internal static class ZpmcContainerReader
{
    internal const int HeaderSize = 16;
    internal const int DefaultMaxContainerBytes = 16 * 1024 * 1024;
    internal const int DefaultMaxPayloadBytes = 16 * 1024 * 1024;

    internal static byte[] Read(
        ReadOnlyMemory<byte> container,
        int maxContainerBytes = DefaultMaxContainerBytes,
        int maxPayloadBytes = DefaultMaxPayloadBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxContainerBytes, HeaderSize);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPayloadBytes);

        if (container.Length > maxContainerBytes)
        {
            throw new InvalidDataException("ZpmC container exceeds the configured compressed size limit.");
        }

        if (container.Length < HeaderSize)
        {
            throw new InvalidDataException("ZpmC header is truncated; 16 bytes are required.");
        }

        ReadOnlySpan<byte> header = container.Span[..HeaderSize];
        if (!header[..4].SequenceEqual("ZpmC"u8))
        {
            throw new InvalidDataException("ZpmC magic is invalid at offset 0.");
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) != 0)
        {
            throw new InvalidDataException("ZpmC version at offset 4 is unsupported; expected zero.");
        }

        ulong declaredSize = BinaryPrimitives.ReadUInt64LittleEndian(header[8..]);
        if (declaredSize > (ulong)maxPayloadBytes || declaredSize > (ulong)Array.MaxLength)
        {
            throw new InvalidDataException("ZpmC declared payload size exceeds the configured or array size limit.");
        }

        ReadOnlySpan<byte> compressed = container.Span[HeaderSize..];
        if (compressed.Length < 2)
        {
            throw new InvalidDataException("ZpmC zlib header is missing or truncated.");
        }

        if ((compressed[0] & 15) != 8 || (compressed[0] >> 4) > 7
            || BinaryPrimitives.ReadUInt16BigEndian(compressed) % 31 != 0)
        {
            throw new InvalidDataException("ZpmC zlib header is invalid.");
        }

        if ((compressed[1] & 0x20) != 0)
        {
            throw new InvalidDataException("ZpmC zlib preset dictionaries are unsupported.");
        }

        byte[] payload = new byte[(int)declaredSize];
        using ExactZlibInputStream input = new(container[HeaderSize..]);
        using ZLibStream inflater = new(input, CompressionMode.Decompress);
        int written = 0;
        while (written < payload.Length)
        {
            int count = inflater.Read(payload.AsSpan(written));
            if (count == 0)
            {
                throw new InvalidDataException("ZpmC inflated payload is shorter than its declared size.");
            }

            written += count;
        }

        // A nonempty read forces checksum/completion validation even for an empty
        // payload or when the output buffer filled before zlib reached its footer.
        Span<byte> extra = stackalloc byte[1];
        if (inflater.Read(extra) != 0)
        {
            throw new InvalidDataException("ZpmC inflated payload is longer than its declared size.");
        }

        if (input.BytesRead != container.Length - HeaderSize)
        {
            throw new InvalidDataException("ZpmC contains trailing bytes after the zlib stream.");
        }

        return payload;
    }
}
