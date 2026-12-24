using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Implements <see cref="LockFactory"/> using native OS file locks. Note that because this LockFactory
/// relies on java.nio.* APIs for locking, any problems with those APIs will cause locking to fail.
/// Specifically, on certain NFS environments the java.nio.* locks will fail (the lock can
/// incorrectly be double acquired) whereas <see cref="SimpleFSLockFactory"/> worked perfectly in those
/// same environments. For NFS based access to an index, it's recommended that you try <see cref="SimpleFSLockFactory"/> first and work around the one limitation that a lock file could be left when
/// the JVM exits abnormally.
/// </para>
/// <para>
/// The primary benefit of <see cref="NativeFSLockFactory"/> is that locks (not the lock file itself)
/// will be properly removed (by the OS) if the JVM has an abnormal exit.
/// </para>
/// <para>
/// Note that, unlike <see cref="SimpleFSLockFactory"/>, the existence of leftover lock files in the
/// filesystem is fine because the OS will free the locks held against these files even though the
/// files still remain. Lucene will never actively remove the lock files, so although you see them,
/// the index may not be locked.
/// </para>
/// <para>
/// Special care needs to be taken if you change the locking implementation: First be certain that
/// no writer is in fact writing to the index otherwise you can easily corrupt your index. Be sure to
/// do the LockFactory change on all Lucene instances and clean up all leftover lock files before
/// starting the new configuration for the first time. Different implementations can not work
/// together!
/// </para>
/// <para>
/// If you suspect that this or any other LockFactory is not working properly in your environment,
/// you can easily test it by using <see cref="VerifyingLockFactory"/>, <c>LockVerifyServer</c> and <c>LockStressTest</c>.
/// </para>
/// <para>
/// This is a singleton, you have to use <c>INSTANCE</c>.
/// </para>
/// </summary>
/// <seealso cref="LockFactory"/>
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

    protected override Lock ObtainFSLock(FSDirectory dir, string lockName)
    {
        FileSystemInfo lockDir = dir.GetDirectory();
        // Ensure that lockDir exists and is a directory.
        // note: this will fail if lockDir is a symlink
        Files.CreateDirectories(lockDir);
        FileSystemInfo lockFile = lockDir.Resolve(lockName);
        IOException creationException = null;
        try
        {
            Files.CreateFile(lockFile);
        }
        catch (IOException ignore)
        {
            // we must create the file to have a truly canonical path.
            // if it's already created, we don't care. if it cant be created, it will fail below.
            creationException = ignore;
        }

        // fails if the lock file does not exist
        FileSystemInfo realPath;
        try
        {
            realPath = lockFile.ToRealPath();
        }
        catch (IOException e)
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
    private static NativeFSLock TryLock(FileSystemInfo path, FileTime creationTime)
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
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, channel);
            throw;
        }
    }

    private static void ClearLockHeld(FileSystemInfo path)
    {
        bool remove = LOCK_HELD.Remove(path.ToString());
        if (remove == false)
        {
            throw new ObjectDisposedException("Lock path was cleared but never marked as held: " + path);
        }
    }

    internal sealed class NativeFSLock : Lock
    {
        internal readonly FileLock @lock;
        internal readonly FileChannel channel;
        internal readonly FileSystemInfo path;
        internal readonly FileTime creationTime;
        internal volatile bool closed;
        internal NativeFSLock(FileLock @lock, FileChannel channel, FileSystemInfo path, FileTime creationTime)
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
                        if (Asserts.Enabled && !(@lock != null))
                            throw new InvalidOperationException("@lock!=null");
                        if (Asserts.Enabled && !(channel != null))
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
