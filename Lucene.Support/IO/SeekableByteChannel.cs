namespace Lucene.Support;

public abstract class SeekableByteChannel : IDisposable
{
    public abstract void Dispose();

    public abstract bool IsOpen { get; }
    public abstract long Count { get; }

    public abstract SeekableByteChannel SetPosition(long seekTo);

    public abstract long Position { get; }

    public abstract int Read(ByteBuffer dst);

    public abstract SeekableByteChannel Truncate(long size);
    public abstract int Write(ByteBuffer src);
}

internal sealed class FileStreamSeekableByteChannel : SeekableByteChannel
{
    private readonly FileStream stream;
    private bool open = true;

    public FileStreamSeekableByteChannel(FileStream stream) => this.stream = stream;

    public override void Dispose()
    {
        open = false;
        stream.Dispose();
    }

    public override bool IsOpen => open;

    public override long Count => stream.Length;

    public override SeekableByteChannel SetPosition(long seekTo)
    {
        stream.Position = seekTo;
        return this;
    }

    public override long Position => stream.Position;

    public override int Read(ByteBuffer dst)
    {
        if (dst.IsReadOnly)
            throw new ArgumentException("Read-only buffer");
        if (dst.Remaining == 0)
            return 0;
        int read = stream.Read(dst.Array, dst.ArrayOffset + dst.Position, dst.Remaining);
        if (read == 0)
            return -1;
        dst.Position += read;
        return read;
    }

    public override SeekableByteChannel Truncate(long size)
    {
        if (size < 0)
            throw new ArgumentException("Negative size");
        if (!stream.CanWrite)
            throw new InvalidOperationException("Channel is not writable");
        if (size < stream.Length)
            stream.SetLength(size);
        if (stream.Position > size)
            stream.Position = size;
        return this;
    }

    public override int Write(ByteBuffer src)
    {
        int remaining = src.Remaining;
        stream.Write(src.Array, src.ArrayOffset + src.Position, remaining);
        src.Position += remaining;
        return remaining;
    }
}
