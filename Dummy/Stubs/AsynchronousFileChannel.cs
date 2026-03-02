
using J2N;
using J2N.IO;

namespace System;
public abstract class AsynchronousFileChannel :IDisposable
{
    public static AsynchronousFileChannel Open(FileSystemInfo directoryInfo, ISet<OpenOption> opts, ExecutorService? executorService)
    {
        throw new NotImplementedException();
    }
    public static AsynchronousFileChannel Open(FileSystemInfo directoryInfo)
    {
        throw new NotImplementedException();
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