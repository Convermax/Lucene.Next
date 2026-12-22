
using J2N.IO;

namespace System;
public abstract class SeekableByteChannel:IDisposable
{
    public abstract void Dispose();

    public abstract bool IsOpen();
    public abstract long Size();

    public abstract SeekableByteChannel Position(long seekTo);

    public abstract long Position();

    public abstract int Read(Special.ByteBuffer dst);

    public abstract SeekableByteChannel Truncate(long size);
    public abstract int Write(Special.ByteBuffer src);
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

    public override bool IsOpen() => open;

    public override long Size() => stream.Length;

    public override SeekableByteChannel Position(long seekTo)
    {
        stream.Position = seekTo;
        return this;
    }

    public override long Position() => stream.Position;

    public override int Read(Special.ByteBuffer dst)
    {
        int read = stream.Read(dst.Array, dst.ArrayOffset + dst.Position, dst.Remaining);
        if (read == 0 && dst.Remaining > 0)
            return -1;
        dst.Position += read;
        return read;
    }

    public override SeekableByteChannel Truncate(long size)
    {
        if (size < stream.Length)
            stream.SetLength(size);
        if (stream.Position > size)
            stream.Position = size;
        return this;
    }

    public override int Write(Special.ByteBuffer src)
    {
        int remaining = src.Remaining;
        stream.Write(src.Array, src.ArrayOffset + src.Position, remaining);
        src.Position += remaining;
        return remaining;
    }
}