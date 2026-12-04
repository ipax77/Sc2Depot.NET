using Sc2Depot.Bsn;

namespace Sc2Depot;

/// <summary>Parses plain-BSN S2QH files offline using the pinned build-96921 Battlenet_Client catalog.</summary>
public static class MatchmakerHeaderParser
{
    /// <summary>Parses exactly one header, copying input bytes so the result owns all retained data.</summary>
    /// <param name="data">A complete plain-BSN S2QH file; keep unchanged during this call. ZpmC wrappers are unsupported.</param>
    /// <param name="options">Resource limits and schema-bound policy, or null for defaults.</param>
    /// <returns>Matchmaker metadata and its complete raw tree.</returns>
    /// <exception cref="InvalidDataException">Input is malformed, unsupported, has trailing bytes, or exceeds limits.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    public static MatchmakerHeader Parse(ReadOnlyMemory<byte> data, MatchmakerHeaderParseOptions? options = null)
    {
        options ??= new();
        BsnDecoderLimits limits = options.CreateLimits();
        if (data.Length > options.MaxInputBytes)
        {
            throw new InvalidDataException("S2QH input exceeds the configured byte limit.");
        }

        return new(S2qhStructuralReader.ReadPayload(data.ToArray(), limits, options.StrictSchemaBounds));
    }

    /// <summary>
    /// Reads one plain-BSN header from the current position through EOF, including non-seekable streams.
    /// Always leaves the stream open. Position is not restored on success or failure.
    /// </summary>
    /// <param name="stream">A readable stream containing exactly one remaining plain-BSN header.</param>
    /// <param name="options">Resource limits and schema-bound policy, or null for defaults.</param>
    /// <returns>Matchmaker metadata independent of the source stream.</returns>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="ArgumentException">The stream is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    /// <exception cref="InvalidDataException">Input is malformed, unsupported, has trailing bytes, or exceeds limits.</exception>
    /// <exception cref="IOException">Reading fails; source I/O errors propagate unchanged.</exception>
    public static MatchmakerHeader Parse(Stream stream, MatchmakerHeaderParseOptions? options = null)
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
                throw new InvalidDataException("S2QH stream exceeds the configured byte limit.");
            }

            buffer.Write(chunk, 0, count);
        }

        // The private buffer is retained by the tree; no caller can mutate it.
        return new(S2qhStructuralReader.ReadPayload(buffer.GetBuffer().AsMemory(0, (int)buffer.Length),
            limits, options.StrictSchemaBounds));
    }
}
