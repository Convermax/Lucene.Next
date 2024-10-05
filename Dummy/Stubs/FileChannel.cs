
using J2N.IO;

namespace System;
public class FileChannel: IDisposable
{
    public static FileChannel Open(DirectoryInfo path, object rEAD)
    {
        throw new NotImplementedException();
    }

    public static FileChannel? Open(DirectoryInfo realPath, StandardOpenOption cREATE, StandardOpenOption wRITE)
    {
        throw new NotImplementedException();
    }

    public long Count()
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public void Force(bool v)
    {
        throw new NotImplementedException();
    }

    public MemorySegment Map(MapMode rEAD_ONLY, long startOffset, long segSize, Arena arena)
    {
        throw new NotImplementedException();
    }

    public int Read(ByteBuffer b, long pos)
    {
        throw new NotImplementedException();
    }

    public FileLock TryLock()
    {
        throw new NotImplementedException();
    }
}