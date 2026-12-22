
using J2N;
using J2N.IO;

namespace System;
public abstract class AsynchronousFileChannel :IDisposable
{
    public static AsynchronousFileChannel Open(FileSystemInfo directoryInfo, ISet<OpenOption> opts, ExecutorService? executorService)
    {
        var optSet = opts is HashSet<OpenOption> hs ? hs : new HashSet<OpenOption>(opts);
        if (directoryInfo is DummyFileSystemInfo dfi)
            return dfi.GetFileSystem().Provider().NewAsynchronousFileChannel(directoryInfo, optSet, executorService, Array.Empty<FileAttribute<object>>());
        var optArr = optSet.ToArray();
        FileMode mode = optArr.Length == 0 ? FileMode.Open : Files.ToMode(optArr);
        FileAccess access = optArr.Length == 0 ? FileAccess.Read : Files.ToAccess(optArr);
        try
        {
            var stream = new FileStream(directoryInfo.FullName, mode, access, FileShare.ReadWrite, 4096, useAsync: true);
            return new AsynchronousFileChannelImpl(stream);
        }
        catch (IOException ioe) when (Files.IsAlreadyExists(ioe))
        {
            throw new FileAlreadyExistsException($"File already exists {directoryInfo.FullName}", ioe) { HResult = ioe.HResult };
        }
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

    public abstract void Read<A>(Special.ByteBuffer dst, long position, A? attachment, CompletionHandler<int, A> handler);

    public abstract Future<int> Read(Special.ByteBuffer dst, long position);

    public abstract AsynchronousFileChannel Truncate(long size);

    public abstract FileLock TryLock(long position, long size, bool shared);

    public abstract void Write<A>(Special.ByteBuffer src, long position, A? attachment, CompletionHandler<int, A> handler);

    public abstract Future<int> Write(Special.ByteBuffer src, long position);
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

    public override void Force(bool metaData) => stream.Flush(metaData);

    public override bool IsOpen() => open;

    public override void Lock<A>(long position, long size, bool shared, A attachment, CompletionHandler<FileLock, A> handler)
    {
        throw new NotImplementedException();
    }

    public override Future<FileLock> Lock(long position, long size, bool shared)
    {
        throw new NotImplementedException();
    }

    public override void Read<A>(Special.ByteBuffer dst, long position, A attachment, CompletionHandler<int, A> handler)
    {
        throw new NotImplementedException();
    }

    public override Future<int> Read(Special.ByteBuffer dst, long position)
    {
        throw new NotImplementedException();
    }

    public override AsynchronousFileChannel Truncate(long size)
    {
        if (size < stream.Length)
            stream.SetLength(size);
        return this;
    }

    public override FileLock TryLock(long position, long size, bool shared)
    {
        stream.Lock(position, size);
        return new FileLock(() => stream.Unlock(position, size));
    }

    public override void Write<A>(Special.ByteBuffer src, long position, A attachment, CompletionHandler<int, A> handler)
    {
        throw new NotImplementedException();
    }

    public override Future<int> Write(Special.ByteBuffer src, long position)
    {
        throw new NotImplementedException();
    }
}