
using J2N;
using J2N.IO;
using J2N.IO.MemoryMappedFiles;
using Microsoft.Win32.SafeHandles;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace System;
public abstract class FileChannel: IDisposable
{
    protected FileChannel()
    {
    }

    public static FileChannel Open(FileSystemInfo path, params OpenOption[]  options)
    {
        if (path is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewFileChannel(path, new HashSet<OpenOption>(options), Array.Empty<FileAttribute<object>>());
        return OpenDefault(path, options);
    }

    internal static FileChannel OpenDefault(FileSystemInfo path, params OpenOption[] options)
    {
        if (!OperatingSystem.IsWindows() && Directory.Exists(path.FullName))
        {
            return new FileChannelImpl(new FileStream(OpenDirectory(path.FullName), FileAccess.Read, 0));
        }

        FileMode mode = options.Length == 0 ? FileMode.Open : Files.ToMode(options);
        FileAccess access = options.Length == 0 ? FileAccess.Read : Files.ToAccess(options);
        try
        {
            return new FileChannelImpl(new FileStream(path.FullName, mode, access, FileShare.ReadWrite, bufferSize: 0));
        }
        catch (IOException ioe) when (Files.IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {path.FullName}", ioe) { HResult = ioe.HResult };
        }
    }

    // .NET refuses to open a directory as a file, so the handle to sync it with comes from libc.
    private static SafeFileHandle OpenDirectory(string path)
    {
        int descriptor = OpenReadOnly(path, 0);
        if (descriptor < 0)
            throw new IOException($"Can't open directory {path}: {Marshal.GetLastPInvokeErrorMessage()}");
        return new SafeFileHandle(descriptor, ownsHandle: true);
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenReadOnly(string path, int flags);

    public abstract long Count();

    public virtual void Dispose()
    {
        ImplCloseChannel();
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
        return TryLock(0, long.MaxValue, false);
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
        RandomAccess.FlushToDisk(stream.SafeFileHandle);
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
        return stream.Position;
    }

    public override FileChannel Position(long newPosition)
    {
        stream.Position = newPosition;
        return this;
    }

    public override int Read(Special.ByteBuffer b, long pos)
    {
        // Java's positional read leaves the channel position alone, so index inputs that share one
        // channel can read concurrently, and it returns -1 at end of file.
        var result = RandomAccess.Read(stream.SafeFileHandle, b.Array.AsSpan(b.ArrayOffset + b.Position, b.Remaining), pos);
        if (result == 0 && b.Remaining > 0)
        {
            return -1;
        }

        b.Position += result;
        return result;
    }

    public override long Read(Special.ByteBuffer[] dsts, int offset, int length)
    {
        throw new NotImplementedException();
    }

    public override int Read(Special.ByteBuffer dst)
    {
        int read = stream.Read(dst.Array, dst.ArrayOffset + dst.Position, dst.Remaining);
        if (read == 0 && dst.Remaining > 0)
            return -1;
        dst.Position += read;
        return read;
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
        if (size < stream.Length)
            stream.SetLength(size);
        if (stream.Position > size)
            stream.Position = size;
        return this;
    }

    public override FileLock TryLock(long position, long size, bool shared)
    {
        if (shared)
            throw new NotSupportedException("shared file locks");
        try
        {
            stream.Lock(position, size);
        }
        catch (IOException e) when (IsLockedByAnother(e))
        {
            return null;
        }
        return new FileLock(() => stream.Unlock(position, size));
    }

    // Windows reports ERROR_LOCK_VIOLATION, Unix the errno EAGAIN or EACCES.
    private static bool IsLockedByAnother(IOException e)
    {
        return OperatingSystem.IsWindows() ? e.HResult == unchecked((int)0x80070021) : e.HResult is 11 or 13 or 35;
    }

    public override int Write(Special.ByteBuffer src)
    {
        int remaining = src.Remaining;
        stream.Write(src.Array, src.ArrayOffset + src.Position, remaining);
        src.Position += remaining;
        return remaining;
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
        stream.Dispose();
    }

    public override void Dispose()
    {
        stream.Dispose();
    }

    public override MemorySegment Map(MapMode mode, long startOffset, long segSize, Arena arena)
    {
        var accMode = mode == MapMode.READ_ONLY ? MemoryMappedFileAccess.Read : throw new NotImplementedException();

        if (segSize == 0)
            return new NullMemorySegment(arena);
        var file = MemoryMappedFile.CreateFromFile(stream, null, stream.Length, accMode, HandleInheritability.None, true);
        var vStream = file.CreateViewAccessor(startOffset, segSize, accMode);
        var segment = new MemorySegmentImpl(vStream, arena, 0, segSize);
        // Closing the arena unmaps the view first; the mapping itself must go too, or Windows keeps
        // the file locked until a finalizer runs.
        arena.OnDispose += (_, _) => file.Dispose();
        return segment;
    }
}