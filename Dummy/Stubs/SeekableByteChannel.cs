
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