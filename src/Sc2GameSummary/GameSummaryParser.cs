using Sc2GameSummary.Bsn;

namespace Sc2GameSummary;

/// <summary>Parses complete S2GS containers offline using the pinned build-96921 client schema.</summary>
public static class GameSummaryParser
{
    /// <summary>Parses one complete container. The result owns its inflated data and does not retain the input.</summary>
    /// <param name="container">The complete ZpmC-wrapped S2GS bytes; keep unchanged during this call.</param>
    /// <param name="options">Limits and schema-bound policy, or null for defaults.</param>
    /// <returns>The typed summary and its complete raw roots.</returns>
    /// <exception cref="InvalidDataException">The container/BSN is malformed, unsupported, or exceeds limits.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    public static GameSummary Parse(ReadOnlyMemory<byte> container, GameSummaryParseOptions? options = null)
    {
        options ??= new();
        BsnDecoderLimits limits = options.CreateLimits();
        return new(S2gsStructuralReader.Read(container, limits, options.StrictSchemaBounds, options.MaxContainerBytes));
    }

    /// <summary>
    /// Reads one container from the current position through EOF, including on non-seekable streams.
    /// Always leaves the stream open. Position is not restored on success or failure.
    /// </summary>
    /// <param name="stream">A readable stream containing exactly one remaining container.</param>
    /// <param name="options">Limits and schema-bound policy, or null for defaults.</param>
    /// <returns>The typed summary, independent of the source stream.</returns>
    /// <exception cref="ArgumentNullException">The stream is null.</exception>
    /// <exception cref="ArgumentException">The stream is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is invalid.</exception>
    /// <exception cref="InvalidDataException">The remaining data is malformed, unsupported, or exceeds limits.</exception>
    /// <exception cref="IOException">Reading the source fails; source I/O errors propagate unchanged.</exception>
    public static GameSummary Parse(Stream stream, GameSummaryParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        options ??= new();
        _ = options.CreateLimits();
        if (!stream.CanRead)
        {
            throw new ArgumentException("The input stream must be readable.", nameof(stream));
        }

        using MemoryStream buffer = new();
        byte[] chunk = new byte[Math.Min(81920, options.MaxContainerBytes)];
        while (true)
        {
            // Read at most one byte past the limit, even without Length/Position.
            int remaining = options.MaxContainerBytes - (int)buffer.Length;
            int count = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, (long)remaining + 1));
            if (count == 0)
            {
                break;
            }

            if (count > remaining)
            {
                throw new InvalidDataException("S2GS stream exceeds the configured compressed size limit.");
            }

            buffer.Write(chunk, 0, count);
        }

        return Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length), options);
    }
}
