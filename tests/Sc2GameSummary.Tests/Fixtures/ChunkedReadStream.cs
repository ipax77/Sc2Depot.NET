namespace Sc2GameSummary.Tests.Fixtures;

// Non-seekable input that can produce short reads and an exact source exception.
internal sealed class ChunkedReadStream(byte[] bytes, int chunkSize = 3, IOException? failure = null) : Stream
{
    internal bool IsDisposed { get; private set; }

    internal int BytesRead { get; private set; }

    public override bool CanRead => !IsDisposed;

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
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (failure is not null)
        {
            throw failure;
        }

        int length = Math.Min(Math.Min(count, chunkSize), bytes.Length - BytesRead);
        bytes.AsSpan(BytesRead, length).CopyTo(buffer.AsSpan(offset, length));
        BytesRead += length;
        return length;
    }

    public override void Flush() => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
