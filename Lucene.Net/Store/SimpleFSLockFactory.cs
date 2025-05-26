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

namespace Org.Apache.Lucene.Store;
public sealed class SimpleFSLockFactory : FSLockFactory
{
    /// <summary>
    /// Singleton instance
    /// </summary>
    public static readonly SimpleFSLockFactory INSTANCE = new SimpleFSLockFactory();
    private SimpleFSLockFactory()
    {
    }

    protected override Org.Apache.Lucene.Store.Lock ObtainFSLock(FSDirectory dir, string lockName)
    {
        System.IO.DirectoryInfo lockDir = dir.GetDirectory();
        // Ensure that lockDir exists and is a directory.
        // note: this will fail if lockDir is a symlink
        Files.CreateDirectories(lockDir);
        System.IO.DirectoryInfo lockFile = lockDir.Resolve(lockName);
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
        catch (UnauthorizedAccessException e)
        {
            // convert optional specific exception to our optional specific exception
            throw new LockObtainFailedException("Lock held elsewhere: " + lockFile, e);
        }

        // used as a best-effort check, to see if the underlying file has changed
        FileTime creationTime = Files.ReadAttributes(lockFile, typeof(BasicFileAttributes)).CreationTime();
        return new SimpleFSLock(lockFile, creationTime);
    }

    internal sealed class SimpleFSLock : Org.Apache.Lucene.Store.Lock
    {
        private readonly System.IO.DirectoryInfo path;
        private readonly FileTime creationTime;
        private volatile bool closed;
        internal SimpleFSLock(System.IO.DirectoryInfo path, FileTime creationTime)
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