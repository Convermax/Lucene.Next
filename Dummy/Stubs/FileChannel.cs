
using J2N.IO;

namespace System;
public abstract class FileChannel: IDisposable
{
    public static FileChannel Open(DirectoryInfo path, object rEAD)
    {
        throw new NotImplementedException();
    }

    public static FileChannel? Open(DirectoryInfo realPath, OpenOption cREATE, OpenOption wRITE)
    {
        throw new NotImplementedException();
    }

    public abstract long Count();

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public abstract void Force(bool v);

    public abstract FileLock Lock(long position, long size, bool shared);

    public MemorySegment Map(MapMode rEAD_ONLY, long startOffset, long segSize, Arena arena)
    {
        throw new NotImplementedException();
    }

    public abstract MappedByteBuffer Map(MapMode mode, long position, long size);
    public abstract long Position();

    public abstract int Read(ByteBuffer b, long pos);

    public abstract long Read(ByteBuffer[] dsts, int offset, int length);
    public abstract int Read(ByteBuffer dst);
    public abstract long TransferFrom(ReadableByteChannel src, long position, long count);
    public abstract long TransferTo(long position, long count, WritableByteChannel target);
    public abstract FileChannel Truncate(long size);

    public FileLock TryLock()
    {
        throw new NotImplementedException();
    }

    public abstract FileLock TryLock(long position, long size, bool shared);
    public abstract int Write(ByteBuffer src);
    public abstract long Write(ByteBuffer[] srcs, int offset, int length);
    protected abstract void ImplCloseChannel();
    public abstract int Write(ByteBuffer src, long position);
    public abstract FileChannel Position(long newPosition);
}