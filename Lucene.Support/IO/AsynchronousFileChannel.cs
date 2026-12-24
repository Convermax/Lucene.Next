namespace Lucene.Support;

public abstract class AsynchronousFileChannel : IDisposable
{
    public static AsynchronousFileChannel Open(FileSystemInfo directoryInfo, ISet<OpenOption> opts, ExecutorService? executorService)
    {
        var optSet = opts is HashSet<OpenOption> hs ? hs : new HashSet<OpenOption>(opts);
        return Files.Provider(directoryInfo).NewAsynchronousFileChannel(directoryInfo, optSet, executorService, Array.Empty<FileAttribute<object>>());
    }

    public static AsynchronousFileChannel Open(FileSystemInfo directoryInfo)
    {
        return Open(directoryInfo, new HashSet<OpenOption>(), null);
    }

    public abstract long Count();

    public abstract void Dispose();

    public abstract void Force(bool metaData);

    public abstract bool IsOpen();

    public abstract void Lock<A>(long position, long size, bool shared, A? attachment, CompletionHandler<FileLock, A> handler);

    public abstract Future<FileLock> Lock(long position, long size, bool shared);

    public abstract void Read<A>(ByteBuffer dst, long position, A? attachment, CompletionHandler<int, A> handler);

    public abstract Future<int> Read(ByteBuffer dst, long position);

    public abstract AsynchronousFileChannel Truncate(long size);

    public abstract FileLock TryLock(long position, long size, bool shared);

    public abstract void Write<A>(ByteBuffer src, long position, A? attachment, CompletionHandler<int, A> handler);

    public abstract Future<int> Write(ByteBuffer src, long position);
}

internal sealed class AsynchronousFileChannelImpl : AsynchronousFileChannel
{
    private readonly FileStream stream;
    private bool open = true;

    public AsynchronousFileChannelImpl(FileStream stream) => this.stream = stream;

    public override long Count() => stream.Length;

    public override void Dispose()
    {
        open = false;
        stream.Dispose();
    }

    public override void Force(bool metaData) => RandomAccess.FlushToDisk(stream.SafeFileHandle);

    public override bool IsOpen() => open;

    public override void Lock<A>(long position, long size, bool shared, A? attachment, CompletionHandler<FileLock, A> handler)
        where A : default
    {
        throw new NotImplementedException();
    }

    public override Future<FileLock> Lock(long position, long size, bool shared)
    {
        throw new NotImplementedException();
    }

    public override void Read<A>(ByteBuffer dst, long position, A? attachment, CompletionHandler<int, A> handler)
        where A : default
    {
        throw new NotImplementedException();
    }

    public override Future<int> Read(ByteBuffer dst, long position)
    {
        throw new NotImplementedException();
    }

    public override AsynchronousFileChannel Truncate(long size)
    {
        if (size < 0)
            throw new ArgumentException("Negative size");
        if (!stream.CanWrite)
            throw new InvalidOperationException("Channel is not writable");
        if (size < stream.Length)
            stream.SetLength(size);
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
        catch (IOException e) when (OperatingSystem.IsWindows() ? e.HResult == unchecked((int)0x80070021) : e.HResult is 11 or 13 or 35)
        {
            return null!;
        }
        return new FileLock(() => stream.Unlock(position, size)) { ChannelOpen = () => open, Position = position, Size = size, Shared = shared };
    }

    public override void Write<A>(ByteBuffer src, long position, A? attachment, CompletionHandler<int, A> handler)
        where A : default
    {
        throw new NotImplementedException();
    }

    public override Future<int> Write(ByteBuffer src, long position)
    {
        throw new NotImplementedException();
    }
}
