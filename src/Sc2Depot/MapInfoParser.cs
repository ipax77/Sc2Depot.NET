using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>Parses plain-BSN S2MI files offline using the pinned build-96921 Battlenet_Client catalog.</summary>
public static class MapInfoParser
{
    /// <summary>Parses exactly one map information document, copying input bytes so the result owns all retained data.</summary>
    /// <param name="data">A complete plain-BSN S2MI file; keep unchanged during this call. ZpmC wrappers are unsupported.</param>
    /// <param name="options">Resource limits and schema-bound policy, or null for defaults.</param>
    /// <returns>Map metadata and its complete raw tree.</returns>
    /// <exception cref="InvalidDataException">Input is malformed, unsupported, has disallowed trailing bytes, or exceeds limits.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    public static MapInfo Parse(ReadOnlyMemory<byte> data, MapInfoParseOptions? options = null)
    {
        options ??= new();
        BsnDecoderLimits limits = options.CreateLimits();
        if (data.Length > options.MaxInputBytes)
        {
            throw new InvalidDataException("S2MI input exceeds the configured byte limit.");
        }

        return ParseOwned(data.ToArray(), limits, options);
    }

    /// <summary>
    /// Reads one plain-BSN map information document from the current position through EOF, including non-seekable streams.
    /// Always leaves the stream open. Position is not restored on success or failure.
    /// </summary>
    /// <param name="stream">A readable stream containing exactly one remaining plain-BSN map information document.</param>
    /// <param name="options">Resource limits and schema-bound policy, or null for defaults.</param>
    /// <returns>Map metadata independent of the source stream.</returns>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="ArgumentException">The stream is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    /// <exception cref="InvalidDataException">Input is malformed, unsupported, has disallowed trailing bytes, or exceeds limits.</exception>
    /// <exception cref="IOException">Reading fails; source I/O errors propagate unchanged.</exception>
    public static MapInfo Parse(Stream stream, MapInfoParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        options ??= new();
        BsnDecoderLimits limits = options.CreateLimits();
        if (!stream.CanRead)
        {
            throw new ArgumentException("The input stream must be readable.", nameof(stream));
        }

        using MemoryStream buffer = new();
        byte[] chunk = new byte[Math.Max(1, Math.Min(81920, options.MaxInputBytes))];
        while (true)
        {
            int remaining = options.MaxInputBytes - (int)buffer.Length;
            int count = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, (long)remaining + 1));
            if (count == 0)
            {
                break;
            }

            if (count > remaining)
            {
                throw new InvalidDataException("S2MI stream exceeds the configured byte limit.");
            }

            buffer.Write(chunk, 0, count);
        }

        // The private buffer is retained by the tree; no caller can mutate it.
        return ParseOwned(buffer.GetBuffer().AsMemory(0, (int)buffer.Length), limits, options);
    }

    private static MapInfo ParseOwned(ReadOnlyMemory<byte> data, BsnDecoderLimits limits, MapInfoParseOptions options)
        => new(S2miStructuralReader.ReadPayload(data, limits, options.StrictSchemaBounds, options.AllowLegacyTrailingByte), data);
}
