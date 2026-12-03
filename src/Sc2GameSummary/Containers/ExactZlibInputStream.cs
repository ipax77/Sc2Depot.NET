namespace Sc2GameSummary.Containers;

// ZLibStream may buffer past the end of its stream and may accept premature EOF.
// Withhold the final input byte until a separate read: a completed zlib stream
// cannot consume it speculatively along with its footer. If it finishes without
// requesting that byte, there is trailing input. If it asks beyond it, the zlib
// stream is truncated. This avoids byte-at-a-time inflation and global switches.
internal sealed class ExactZlibInputStream(ReadOnlyMemory<byte> bytes) : Stream
{
    internal int BytesRead { get; private set; }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        int remaining = bytes.Length - BytesRead;
        if (remaining == 0)
        {
            throw new InvalidDataException("ZpmC zlib stream is missing or truncated.");
        }

        int count = Math.Min(buffer.Length, remaining > 1 ? remaining - 1 : 1);
        bytes.Span.Slice(BytesRead, count).CopyTo(buffer);
        BytesRead += count;
        return count;
    }

    public override void Flush() => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
