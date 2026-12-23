using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using ConcurrentCollections;

namespace Lucene.Store;
public sealed class NativeFSLockFactory : FSLockFactory
{
    /// <summary>
    /// Singleton instance
    /// </summary>
    public static readonly NativeFSLockFactory INSTANCE = new NativeFSLockFactory();
    private static readonly ISet<string> LOCK_HELD = Collections.SynchronizedSet(new HashSet<string>());
    private NativeFSLockFactory()
    {
    }

    protected override Lucene.Store.Lock ObtainFSLock(FSDirectory dir, string lockName)
    {
        System.IO.FileSystemInfo lockDir = dir.GetDirectory();
        // Ensure that lockDir exists and is a directory.
        // note: this will fail if lockDir is a symlink
        Files.CreateDirectories(lockDir);
        System.IO.FileSystemInfo lockFile = lockDir.Resolve(lockName);
        System.IO.IOException creationException = null;
        try
        {
            Files.CreateFile(lockFile);
        }
        catch (System.IO.IOException ignore)
        {
            // we must create the file to have a truly canonical path.
            // if it's already created, we don't care. if it cant be created, it will fail below.
            creationException = ignore;
        }

        // fails if the lock file does not exist
        System.IO.FileSystemInfo realPath;
        try
        {
            realPath = lockFile.ToRealPath();
        }
        catch (System.IO.IOException e)
        {
            // if we couldn't resolve the lock file, it might be because we couldn't create it.
            // so append any exception from createFile as a suppressed exception, in case its useful
            if (creationException != null)
            {
                e.AddSuppressed(creationException);
            }

            throw;
        }

        // used as a best-effort check, to see if the underlying file has changed
        FileTime creationTime = Files.ReadAttributes(realPath, typeof(BasicFileAttributes)).CreationTime();
        if (LOCK_HELD.Add(realPath.ToString()))
        {
            NativeFSLock @lock = null;
            try
            {
                @lock = TryLock(realPath, creationTime);
                return @lock;
            }
            finally
            {
                if (@lock == null)
                {
                    ClearLockHeld(realPath);
                }
            }
        }
        else
        {
            throw new LockObtainFailedException("Lock held by this virtual machine: " + realPath);
        }
    }

    /// <summary>
    /// Attempts to obtain the lock without blocking.
    /// </summary>
    /// <returns>a NativeFSLock if successful</returns>
    /// <exception cref = "IOException">if not successful</exception>
    private static NativeFSLock TryLock(System.IO.FileSystemInfo path, FileTime creationTime)
    {
        FileChannel channel = null;
        FileLock @lock = null;
        try
        {
            channel = FileChannel.Open(path, OpenOption.CREATE, OpenOption.WRITE);
            @lock = channel.TryLock();
            if (@lock != null)
            {
                return new NativeFSLock(@lock, channel, path, creationTime);
            }
            else
            {
                throw new LockObtainFailedException("Lock held by another program: " + path);
            }
        }
        finally
        {
            if (@lock == null)
            {
                // not successful - clear up and move out
                IOUtils.CloseWhileHandlingException(channel); // TODO: addSuppressed
            }
        }
    }

    private static void ClearLockHeld(System.IO.FileSystemInfo path)
    {
        bool remove = LOCK_HELD.Remove(path.ToString());
        if (remove == false)
        {
            throw new ObjectDisposedException("Lock path was cleared but never marked as held: " + path);
        }
    }

    internal sealed class NativeFSLock : Lucene.Store.Lock
    {
        internal readonly FileLock @lock;
        internal readonly FileChannel channel;
        internal readonly System.IO.FileSystemInfo path;
        internal readonly FileTime creationTime;
        internal volatile bool closed;
        internal NativeFSLock(FileLock @lock, FileChannel channel, System.IO.FileSystemInfo path, FileTime creationTime)
        {
            this.@lock = @lock;
            this.channel = channel;
            this.path = path;
            this.creationTime = creationTime;
        }

        public override void EnsureValid()
        {
            if (closed)
            {
                throw new ObjectDisposedException("Lock instance already released: " + this);
            }

            // check we are still in the locks map (some debugger or something crazy didn't remove us)
            if (!LOCK_HELD.Contains(path.ToString()))
            {
                throw new ObjectDisposedException("Lock path unexpectedly cleared from map: " + this);
            }

            // check our lock wasn't invalidated.
            if (!@lock.IsValid())
            {
                throw new ObjectDisposedException("FileLock invalidated by an external force: " + this);
            }

            // try to validate the underlying file descriptor.
            // this will throw IOException if something is wrong.
            long size = channel.Count();
            if (size != 0)
            {
                throw new ObjectDisposedException("Unexpected lock file size: " + size + ", (lock=" + this + ")");
            }

            // try to validate the backing file name, that it still exists,
            // and has the same creation time as when we obtained the lock.
            // if it differs, someone deleted our lock file (and we are ineffective)
            FileTime ctime = Files.ReadAttributes(path, typeof(BasicFileAttributes)).CreationTime();
            if (!creationTime.Equals(ctime))
            {
                throw new ObjectDisposedException("Underlying file changed by an external force at " + ctime + ", (lock=" + this + ")");
            }
        }

        public override void Dispose()
        {
            lock (this)
            {
                if (closed)
                {
                    return;
                }

                // NOTE: we don't validate, as unlike SimpleFSLockFactory, we can't break others locks
                // first release the lock, then the channel
                try
                {
                    using (FileChannel channel = this.channel)
                    using (FileLock @lock = this.@lock)
                    {
                        if (!(@lock != null))
                            throw new InvalidOperationException("@lock!=null");
                        if (!(channel != null))
                            throw new InvalidOperationException("channel!=null");
                    }
                }
                finally
                {
                    closed = true;
                    ClearLockHeld(path);
                }
            }
        }

        public override string ToString()
        {
            return "NativeFSLock(path=" + path + ",impl=" + @lock + ",creationTime=" + creationTime + ")";
        }
    }
}
