
using J2N;
using J2N.IO;
using J2N.IO.MemoryMappedFiles;
using System.IO;
using System.IO.MemoryMappedFiles;

namespace System;
public abstract class FileChannel: IDisposable
{
    protected FileChannel()
    {
    }

    public static FileChannel Open(FileSystemInfo path, params OpenOption[]  options)
    {
        if (options.Contains(OpenOption.READ) && !options.Contains(OpenOption.WRITE) && !options.Contains(OpenOption.CREATE))
        {
            return new FileChannelImpl(Files.NewInputStream(path, options));
        }
        else if (options.Contains(OpenOption.WRITE) && !options.Contains(OpenOption.READ) )
        {
            return new FileChannelImpl((FileStream)Files.NewOutputStream(path, options));
        }
        else
        {
            return new FileChannelImpl(Files.NewInputStream(path));
        }
    }

    public abstract long Count();

    public virtual void Dispose()
    {
    }

    public abstract void Force(bool v);

    public abstract FileLock Lock(long position, long size, bool shared);

    public virtual MemorySegment Map(MapMode rEAD_ONLY, long startOffset, long segSize, Arena arena)
    {
        throw new NotSupportedException();
    }

    public abstract MappedByteBuffer Map(MapMode mode, long position, long size);
    public abstract long Position();

    public abstract int Read(Special.ByteBuffer b, long pos);

    public abstract long Read(Special.ByteBuffer[] dsts, int offset, int length);
    public abstract int Read(Special.ByteBuffer dst);
    public abstract long TransferFrom(ReadableByteChannel src, long position, long count);
    public abstract long TransferTo(long position, long count, WritableByteChannel target);
    public abstract FileChannel Truncate(long size);

    public virtual FileLock TryLock()
    {
        throw new NotImplementedException();
    }

    public abstract FileLock TryLock(long position, long size, bool shared);
    public abstract int Write(Special.ByteBuffer src);
    public abstract long Write(Special.ByteBuffer[] srcs, int offset, int length);
    protected abstract void ImplCloseChannel();
    public abstract int Write(Special.ByteBuffer src, long position);
    public abstract FileChannel Position(long newPosition);
}

internal class FileChannelImpl : FileChannel
{

    private FileStream stream;

    public FileChannelImpl(FileStream stream)
    {
        this.stream = stream;

    }

    public override long Count()
    {
        return stream.Length;
    }

    public override void Force(bool v)
    {
        stream.Flush();
    }

    public override FileLock Lock(long position, long size, bool shared)
    {
        throw new NotImplementedException();
    }

    public override MappedByteBuffer Map(MapMode mode, long position, long size)
    {
        throw new NotImplementedException();
    }

    public override long Position()
    {
        throw new NotImplementedException();
    }

    public override FileChannel Position(long newPosition)
    {
        throw new NotImplementedException();
    }

    public override int Read(Special.ByteBuffer b, long pos)
    {
        var oldPos = stream.Position;
        stream.Position = pos;
        var content = new byte[b.Limit - b.Position];
        var result = stream.Read(content);
        b.Put(content, 0, result);
        stream.Position = oldPos;
        return result;
    }

    public override long Read(Special.ByteBuffer[] dsts, int offset, int length)
    {
        throw new NotImplementedException();
    }

    public override int Read(Special.ByteBuffer dst)
    {
        throw new NotImplementedException();
    }

    public override long TransferFrom(ReadableByteChannel src, long position, long count)
    {
        throw new NotImplementedException();
    }

    public override long TransferTo(long position, long count, WritableByteChannel target)
    {
        throw new NotImplementedException();
    }

    public override FileChannel Truncate(long size)
    {
        throw new NotImplementedException();
    }

    public override FileLock TryLock(long position, long size, bool shared)
    {
        throw new NotImplementedException();
    }

    public override int Write(Special.ByteBuffer src)
    {
        throw new NotImplementedException();
    }

    public override long Write(Special.ByteBuffer[] srcs, int offset, int length)
    {
        throw new NotImplementedException();
    }

    public override int Write(Special.ByteBuffer src, long position)
    {
        throw new NotImplementedException();
    }

    protected override void ImplCloseChannel()
    {
        throw new NotImplementedException();
    }

    public override void Dispose()
    {
        stream.Dispose();
    }

    public override FileLock TryLock()
    {
        stream.Lock(0, stream.Length);
        return new FileLock(() => stream.Unlock(0, stream.Length));
    }

    public override MemorySegment Map(MapMode mode, long startOffset, long segSize, Arena arena)
    {
        var accMode = mode == MapMode.READ_ONLY ? MemoryMappedFileAccess.Read : throw new NotImplementedException();

        if (segSize == 0)
            return new NullMemorySegment(arena);
        var file = MemoryMappedFile.CreateFromFile(stream, null, stream.Length, accMode, HandleInheritability.None, true);
        var vStream = file.CreateViewStream(startOffset, segSize, accMode);
        return new MemorySegmentImpl(vStream, arena, 0, segSize);
    }
}