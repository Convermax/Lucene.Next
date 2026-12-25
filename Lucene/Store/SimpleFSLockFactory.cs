namespace Lucene.Store;

/// <summary>
/// <para>
/// Implements <see cref="LockFactory"/> using <c>Files.CreateFile</c>.
/// </para>
/// <para>
/// The main downside with using this API for locking is that the Lucene write lock may not be
/// released when the JVM exits abnormally.
/// </para>
/// <para>
/// When this happens, an <see cref="LockObtainFailedException"/> is hit when trying to create a writer,
/// in which case you may need to explicitly clear the lock file first by manually removing the file.
/// But, first be certain that no writer is in fact writing to the index otherwise you can easily
/// corrupt your index.
/// </para>
/// <para>
/// Special care needs to be taken if you change the locking implementation: First be certain that
/// no writer is in fact writing to the index otherwise you can easily corrupt your index. Be sure to
/// do the LockFactory change all Lucene instances and clean up all leftover lock files before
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
public sealed class SimpleFSLockFactory : FSLockFactory
{
    /// <summary>
    /// Singleton instance
    /// </summary>
    public static readonly SimpleFSLockFactory Instance = new SimpleFSLockFactory();
    private SimpleFSLockFactory()
    {
    }

    protected override Lock ObtainFSLock(FSDirectory dir, string lockName)
    {
        FileSystemInfo lockDir = dir.GetDirectory();
        // Ensure that lockDir exists and is a directory.
        // note: this will fail if lockDir is a symlink
        Files.CreateDirectories(lockDir);
        FileSystemInfo lockFile = lockDir.Resolve(lockName);
        // create the file: this will fail if it already exists
        try
        {
            Files.CreateFile(lockFile);
        }
        catch (FileAlreadyExistsException e)
        {
            // convert optional specific exception to our optional specific exception
            throw new LockObtainFailedException("Lock held elsewhere: " + lockFile, e);
        }
        catch (AccessDeniedException e)
        {
            // convert optional specific exception to our optional specific exception
            throw new LockObtainFailedException("Lock held elsewhere: " + lockFile, e);
        }

        // used as a best-effort check, to see if the underlying file has changed
        FileTime creationTime = Files.ReadAttributes(lockFile, typeof(BasicFileAttributes)).CreationTime();
        return new SimpleFSLock(lockFile, creationTime);
    }

    internal sealed class SimpleFSLock : Lock
    {
        private readonly FileSystemInfo path;
        private readonly FileTime creationTime;
        private volatile bool closed;
        internal SimpleFSLock(FileSystemInfo path, FileTime creationTime)
        {
            this.path = path;
            this.creationTime = creationTime;
        }

        public override void EnsureValid()
        {
            if (closed)
            {
                throw new ObjectDisposedException("Lock instance already released: " + this);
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

                try
                {
                    // NOTE: unlike NativeFSLockFactory, we can potentially delete someone else's
                    // lock if things have gone wrong. we do best-effort check (ensureValid) to
                    // avoid doing this.
                    try
                    {
                        EnsureValid();
                    }
                    catch (Exception exc)
                    {
                        // notify the user they may need to intervene.
                        throw new LockReleaseFailedException("Lock file cannot be safely removed. Manual intervention is recommended.", exc);
                    }

                    // we did a best effort check, now try to remove the file. if something goes wrong,
                    // we need to make it clear to the user that the directory may still remain locked.
                    try
                    {
                        Files.Delete(path);
                    }
                    catch (Exception exc)
                    {
                        throw new LockReleaseFailedException("Unable to remove lock file. Manual intervention is recommended", exc);
                    }
                }
                finally
                {
                    closed = true;
                }
            }
        }

        public override string ToString()
        {
            return "SimpleFSLock(path=" + path + ",creationTime=" + creationTime + ")";
        }
    }
}
