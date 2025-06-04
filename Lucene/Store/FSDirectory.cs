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
public abstract class FSDirectory : BaseDirectory
{
    // The underlying filesystem directory
    protected readonly System.IO.FileSystemInfo directory;
    /// <summary>
    /// Maps files that we are trying to delete (or we tried already but failed) before attempting to
    /// delete that key.
    /// </summary>
    private readonly ConcurrentHashSet<string> pendingDeletes = new ConcurrentHashSet<string>();
    private readonly AtomicInt32 opsSinceLastDelete = new AtomicInt32();
    /// <summary>
    /// Used to generate temp file names in {@link #createTempOutput}.
    /// </summary>
    private readonly AtomicInt64 nextTempFileCounter = new AtomicInt64();
    /// <summary>
    /// Create a new FSDirectory for the named location (ctor for subclasses). The directory is created
    /// at the named location if it does not yet exist.
    /// 
    /// <p>{@code FSDirectory} resolves the given Path to a canonical / real path to ensure it can
    /// correctly lock the index directory and no other process can interfere with changing possible
    /// symlinks to the index directory inbetween. If you want to use symlinks and change them
    /// dynamically, close all {@code IndexWriters} and create a new {@code FSDirectory} instance.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use, or null for the default ({@link
    ///     NativeFSLockFactory});</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    protected FSDirectory(System.IO.FileSystemInfo path, LockFactory lockFactory) : base(lockFactory)
    {
        // If only read access is permitted, createDirectories fails even if the directory already
        // exists.
        if (!Files.IsDirectory(path))
        {
            // create directory, if it doesn't exist
            Files.CreateDirectories(path);
        }

        directory = path.ToRealPath();
    }

    /// <summary>
    /// Creates an FSDirectory instance, trying to pick the best implementation given the current
    /// environment. The directory returned uses the {@link NativeFSLockFactory}. The directory is
    /// created at the named location if it does not yet exist.
    /// 
    /// <p>{@code FSDirectory} resolves the given Path when calling this method to a canonical / real
    /// path to ensure it can correctly lock the index directory and no other process can interfere
    /// with changing possible symlinks to the index directory inbetween. If you want to use symlinks
    /// and change them dynamically, close all {@code IndexWriters} and create a new {@code
    /// FSDirectory} instance.
    /// 
    /// <p>Currently this returns {@link MMapDirectory} for Linux, MacOSX, Solaris, and Windows 64-bit
    /// JREs, and {@link NIOFSDirectory} for other JREs. It is highly recommended that you consult the
    /// implementation's documentation for your platform before using this method.
    /// 
    /// <p><b>NOTE</b>: this method may suddenly change which implementation is returned from release
    /// to release, in the event that higher performance defaults become possible; if the precise
    /// implementation is important to your application, please instantiate it directly, instead. For
    /// optimal performance you should consider using {@link MMapDirectory} on 64 bit JVMs.
    /// 
    /// <p>See <a href="#subclasses">above</a>
    /// </summary>
    public static FSDirectory Open(System.IO.FileSystemInfo path)
    {
        return Open(path, FSLockFactory.GetDefault());
    }

    /// <summary>
    /// Just like {@link #open(Path)}, but allows you to also specify a custom {@link LockFactory}.
    /// </summary>
    public static FSDirectory Open(System.IO.FileSystemInfo path, LockFactory lockFactory)
    {
        if (Constants.JRE_IS_64BIT)
        {
            return new MMapDirectory(path, lockFactory);
        }
        else
        {
            return new NIOFSDirectory(path, lockFactory);
        }
    }

    /// <summary>
    /// Lists all files (including subdirectories) in the directory.
    /// </summary>
    /// <exception cref = "IOException">if there was an I/O error during listing</exception>
    public static string[] ListAll(System.IO.FileSystemInfo dir)
    {
        return ListAll(dir, null);
    }

    private static string[] ListAll(System.IO.FileSystemInfo dir, IReadOnlyCollection<string> skipNames)
    {
        IList<string> entries = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                string name = path.GetFileName().ToString();
                if (skipNames == null || skipNames.Contains(name) == false)
                {
                    entries.Add(name);
                }
            }
        }

        string[] array = entries.ToArray<String[]>();
        // Directory.listAll javadocs state that we sort the results here, so we don't let filesystem
        // specifics leak out of this abstraction:
        DummyArrays.Sort(array);
        return array;
    }

    public override string[] ListAll()
    {
        EnsureOpen();
        return ListAll(directory, pendingDeletes);
    }

    public override long FileLength(string name)
    {
        EnsureOpen();
        if (pendingDeletes.Contains(name))
        {
            throw new System.IO.FileNotFoundException("file \"" + name + "\" is pending delete");
        }

        return Files.Size(directory.Resolve(name));
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        MaybeDeletePendingFiles();
        // If this file was pending delete, we are now bringing it back to life:
        if (pendingDeletes.TryRemove(name))
        {
            // try again to delete it - this is the best effort
            PrivateDeleteFile(name, true);
            // watch out - if the delete fails it put
            pendingDeletes.TryRemove(name);
        }

        return new FSIndexOutput(this, name);
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        MaybeDeletePendingFiles();
        while (true)
        {
            try
            {
                string name = GetTempFileName(prefix, suffix, nextTempFileCounter.GetAndIncrement());
                if (pendingDeletes.Contains(name))
                {
                    continue;
                }

                return new FSIndexOutput(this, name, OpenOption.WRITE, OpenOption.CREATE_NEW);
            }
            catch (FileAlreadyExistsException _)
            {
            }
        }
    }

    protected virtual void EnsureCanRead(string name)
    {
        if (pendingDeletes.Contains(name))
        {
            throw new System.IO.FileNotFoundException("file \"" + name + "\" is pending delete and cannot be opened for read");
        }
    }

    public override void Sync(ICollection<string> names)
    {
        EnsureOpen();
        foreach (string name in names)
        {
            Fsync(name);
        }

        MaybeDeletePendingFiles();
    }

    public override void Rename(string source, string dest)
    {
        EnsureOpen();
        if (pendingDeletes.Contains(source))
        {
            throw new System.IO.FileNotFoundException("file \"" + source + "\" is pending delete and cannot be moved");
        }

        MaybeDeletePendingFiles();
        if (pendingDeletes.TryRemove(dest))
        {
            // try again to delete it - this is the best effort
            PrivateDeleteFile(dest, true);
            // watch out if the delete fails, it's back in here
            pendingDeletes.TryRemove(dest);
        }

        Files.Move(directory.Resolve(source), directory.Resolve(dest), StandardCopyOption.ATOMIC_MOVE);
    }

    public override void SyncMetaData()
    {
        // TODO: to improve listCommits(), IndexFileDeleter could call this after deleting segments_Ns
        EnsureOpen();
        IOUtils.Fsync(directory, true);
        MaybeDeletePendingFiles();
    }

    public override void Dispose()
    {
        lock (this)
        {
            isOpen = false;
            DeletePendingFiles();
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>the underlying filesystem directory</returns>
    public virtual System.IO.FileSystemInfo GetDirectory()
    {
        EnsureOpen();
        return directory;
    }

    public override string ToString()
    {
        return this.GetType().GetSimpleName() + "@" + directory + " lockFactory=" + lockFactory;
    }

    protected virtual void Fsync(string name)
    {
        IOUtils.Fsync(directory.Resolve(name), false);
    }

    public override void DeleteFile(string name)
    {
        if (pendingDeletes.Contains(name))
        {
            throw new System.IO.FileNotFoundException("file \"" + name + "\" is already pending delete");
        }

        PrivateDeleteFile(name, false);
        MaybeDeletePendingFiles();
    }

    /// <summary>
    /// Try to delete any pending files that we had previously tried to delete but failed because we
    /// are on Windows and the files were still held open.
    /// </summary>
    public virtual void DeletePendingFiles()
    {
        lock (this)
        {
            if (pendingDeletes.IsEmpty() == false)
            {
                // TODO: we could fix IndexInputs from FSDirectory subclasses to call this when they are
                // closed?
                // Clone the set since we mutate it in privateDeleteFile:
                foreach (string name in new HashSet<string>(pendingDeletes))
                {
                    PrivateDeleteFile(name, true);
                }
            }
        }
    }

    private void MaybeDeletePendingFiles()
    {
        if (pendingDeletes.IsEmpty() == false)
        {
            // This is a silly heuristic to try to avoid O(N^2), where N = number of files pending
            // deletion, behaviour on Windows:
            int count = opsSinceLastDelete.IncrementAndGet();
            if (count >= pendingDeletes.Count)
            {
                opsSinceLastDelete.AddAndGet(-count);
                DeletePendingFiles();
            }
        }
    }

    private void PrivateDeleteFile(string name, bool isPendingDelete)
    {
        try
        {
            Files.Delete(directory.Resolve(name));
            pendingDeletes.TryRemove(name);
        }
        catch (System.IO.FileNotFoundException e)
        {
            // We were asked to delete a non-existent file:
            pendingDeletes.TryRemove(name);
            if (isPendingDelete && Constants.WINDOWS)
            {
            }
            else
            {
                throw;
            }
            else
            {
                throw e;
            }
        }
        catch (System.IO.IOException _)
        {
            // On windows, a file delete can fail because there's still an open
            // file handle against it.  We record this in pendingDeletes and
            // try again later.
            // TODO: this is hacky/lenient (we don't know which IOException this is), and
            // it should only happen on filesystems that can do this, so really we should
            // move this logic to WindowsDirectory or something
            // TODO: can/should we do if (Constants.WINDOWS) here, else throw the exc?
            // but what about a Linux box with a CIFS mount?
            pendingDeletes.Add(name);
        }
    }

    internal sealed class FSIndexOutput : OutputStreamIndexOutput
    {
        /// <summary>
        /// We set the chunk size to 8192 bytes as the maximum I/O unit. Under the hood, {@link
        /// java.nio.channels.FileChannel#write} with a heap ByteBuffer allocates a thread-local
        /// temporary direct ByteBuffer and copies data into it before issuing the native write. Capping
        /// the chunk size prevents bloating that native buffer, which is cached per-thread and reused
        /// across writes.
        /// </summary>
        internal static readonly int CHUNK_SIZE = 8192;
        public FSIndexOutput(FSDirectory pclass, string name) : this(pclass, name, OpenOption.WRITE, OpenOption.CREATE_NEW)
        {
        }

        internal FSIndexOutput(FSDirectory pclass, string name, params OpenOption[] options) : base("FSIndexOutput(path=\"" + pclass.directory.Resolve(name) + "\")", name, new AnonymousFilterOutputStream(Files.NewOutputStream(pclass.directory.Resolve(name), options)), CHUNK_SIZE)
        {
            this.pclass = pclass;
        }

        private sealed class AnonymousFilterOutputStream : FilterOutputStream
        {
            private Stream v;

            public AnonymousFilterOutputStream(Stream v):base(v)
            {
                this.v = v;
            }

            // This implementation ensures, that we never write more than CHUNK_SIZE bytes:
            public override void Write(byte[] b, int offset, int length)
            {
                while (length > 0)
                {
                    int chunk = Math.Min(length, CHUNK_SIZE);
                    @out.Write(b, offset, chunk);
                    length -= chunk;
                    offset += chunk;
                }
            }
        }

        private readonly FSDirectory pclass;
    }

    public override ISet<string> GetPendingDeletions()
    {
        lock (this)
        {
            DeletePendingFiles();
            if (pendingDeletes.IsEmpty())
            {
                return Collections.EmptySet<string>();
            }
            else
            {
                return pendingDeletes.ToHashSet();
            }
        }
    }
}