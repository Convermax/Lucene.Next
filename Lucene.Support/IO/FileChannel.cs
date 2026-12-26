using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Lucene.Support;

public abstract class FileChannel : IDisposable
{
    protected FileChannel()
    {
    }

    public static FileChannel Open(FileSystemInfo path, params OpenOption[] options)
    {
        return Files.Provider(path).NewFileChannel(path, new HashSet<OpenOption>(options), Array.Empty<FileAttribute<object>>());
    }

    internal static FileChannel OpenDefault(FileSystemInfo path, params OpenOption[] options)
    {
        if (!OperatingSystem.IsWindows() && Directory.Exists(path.FullName))
        {
            return new FileChannelImpl(new FileStream(OpenDirectory(path.FullName), FileAccess.Read, 0));
        }

        return new FileChannelImpl(Files.OpenStream(path, options, FileShare.ReadWrite, bufferSize: 0));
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

    public abstract long Count { get; }

    public virtual void Dispose()
    {
        ImplCloseChannel();
    }

    public abstract void Force(bool v);

    public abstract FileLock Lock(long position, long size, bool shared);

    public virtual MemorySegment Map(MapMode mode, long startOffset, long segSize, Arena arena)
    {
        throw new NotSupportedException();
    }

    public abstract MappedByteBuffer Map(MapMode mode, long position, long size);
    public abstract long Position { get; }

    public abstract int Read(ByteBuffer b, long pos);

    public abstract long Read(ByteBuffer[] dsts, int offset, int length);
    public abstract int Read(ByteBuffer dst);
    public abstract long TransferFrom(ReadableByteChannel src, long position, long count);
    public abstract long TransferTo(long position, long count, WritableByteChannel target);
    public abstract FileChannel Truncate(long size);

    public virtual FileLock TryLock()
    {
        return TryLock(0, long.MaxValue, false);
    }

    public abstract FileLock TryLock(long position, long size, bool shared);
    public abstract int Write(ByteBuffer src);
    public abstract long Write(ByteBuffer[] srcs, int offset, int length);
    protected abstract void ImplCloseChannel();
    public abstract int Write(ByteBuffer src, long position);
    public abstract FileChannel SetPosition(long newPosition);
}

internal class FileChannelImpl : FileChannel
{
    private FileStream stream;
    // Asked for its handle, a FileStream first moves the position of the file, a system call that takes a lock where threads share the file
    private readonly SafeFileHandle handle;
    private bool open = true;

    public FileChannelImpl(FileStream stream)
    {
        this.stream = stream;
        this.handle = stream.SafeFileHandle;
    }

    public override long Count => stream.Length;

    public override void Force(bool v)
    {
        RandomAccess.FlushToDisk(handle);
    }

    public override FileLock Lock(long position, long size, bool shared)
    {
        throw new NotImplementedException();
    }

    public override MappedByteBuffer Map(MapMode mode, long position, long size)
    {
        throw new NotImplementedException();
    }

    public override long Position => stream.Position;

    public override FileChannel SetPosition(long newPosition)
    {
        stream.Position = newPosition;
        return this;
    }

    public override int Read(ByteBuffer b, long pos)
    {
        if (b.IsReadOnly)
            throw new ArgumentException("Read-only buffer");
        if (pos < 0)
            throw new ArgumentException("Negative position");
        if (b.Remaining == 0)
            return 0;
        // Java's positional read leaves the channel position alone, so index inputs that share one
        // channel can read concurrently, and it returns -1 at end of file.
        var result = RandomAccess.Read(handle, b.Array.AsSpan(b.ArrayOffset + b.Position, b.Remaining), pos);
        if (result == 0)
        {
            return -1;
        }

        b.Position += result;
        return result;
    }

    public override long Read(ByteBuffer[] dsts, int offset, int length)
    {
        throw new NotImplementedException();
    }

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
        return new FileLock(() => stream.Unlock(position, size)) { ChannelOpen = () => open, Position = position, Size = size, Shared = shared };
    }

    // Windows reports ERROR_LOCK_VIOLATION, Unix the errno EAGAIN or EACCES.
    private static bool IsLockedByAnother(IOException e)
    {
        return OperatingSystem.IsWindows() ? e.HResult == unchecked((int)0x80070021) : e.HResult is 11 or 13 or 35;
    }

    public override int Write(ByteBuffer src)
    {
        int remaining = src.Remaining;
        stream.Write(src.Array, src.ArrayOffset + src.Position, remaining);
        src.Position += remaining;
        return remaining;
    }

    public override long Write(ByteBuffer[] srcs, int offset, int length)
    {
        throw new NotImplementedException();
    }

    public override int Write(ByteBuffer src, long position)
    {
        if (position < 0)
            throw new ArgumentException("Negative position");
        if (!stream.CanWrite)
            throw new InvalidOperationException("Channel is not writable");
        int remaining = src.Remaining;
        if (remaining == 0)
            return 0;
        RandomAccess.Write(handle, src.Array.AsSpan(src.ArrayOffset + src.Position, remaining), position);
        src.Position += remaining;
        return remaining;
    }

    protected override void ImplCloseChannel()
    {
        open = false;
        stream.Dispose();
    }

    public override void Dispose()
    {
        open = false;
        stream.Dispose();
    }

    public override unsafe MemorySegment Map(MapMode mode, long startOffset, long segSize, Arena arena)
    {
        var accMode = mode == MapMode.ReadOnly ? MemoryMappedFileAccess.Read : throw new NotImplementedException();

        if (segSize == 0)
            return new MemorySegment(null, 0, arena);
        var file = MemoryMappedFile.CreateFromFile(stream, null, stream.Length, accMode, HandleInheritability.None, true);
        var view = file.CreateViewAccessor(startOffset, segSize, accMode);
        byte* address = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref address);
        arena.OnDispose += (_, _) =>
        {
            view.SafeMemoryMappedViewHandle.ReleasePointer();
            view.Dispose();
            // The mapping itself must go too, or Windows keeps the file locked until a finalizer runs.
            file.Dispose();
        };
        return new MemorySegment(address + view.PointerOffset, segSize, arena);
    }
}
