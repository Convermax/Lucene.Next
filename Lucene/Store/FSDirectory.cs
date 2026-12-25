using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Base class for Directory implementations that store index files in the file system.  There are currently two core subclasses:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="MMapDirectory"/> uses memory-mapped IO when reading. This is a good choice if you have
///       plenty of virtual memory relative to your index size, eg if you are running on a 64 bit
///       JRE, or you are running on a 32 bit JRE but your index sizes are small enough to fit into
///       the virtual memory space. This class will use the modern <c>java.lang.foreign.MemorySegment</c> API available since Java 21 which allows to safely unmap
///       previously mmapped files after closing the <see cref="IndexInput"/>s. There is no need to enable
///       the "preview feature" of your Java version; it works out of box with some compilation
///       tricks. For more information about the foreign memory API read documentation of the <c>java.lang.foreign</c> package and <see href="https://blog.thetaphi.de/2012/07/use-lucenes-mmapdirectory-on-64bit.html">Uwe's blog
///       post</see>.</description></item>
/// <item><description><see cref="NIOFSDirectory"/> uses java.nio's FileChannel's positional io when reading to avoid
///       synchronization when reading from the same file. Unfortunately, due to a Windows-only <see href="https://bugs.java.com/bugdatabase/view_bug?bug_id=6265734">Sun JRE bug</see> this is a
///       poor choice for Windows, but on all other platforms this is the preferred choice.
///       Applications using <c>ThreadWrapper.Interrupt()</c> or <c>Future.Cancel(bool)</c> should use
///       <c>RAFDirectory</c> instead, which is provided in the <c>misc</c> module. See <see cref="NIOFSDirectory"/> javadoc for details.</description></item>
/// </list>
/// <para>
/// Unfortunately, because of system peculiarities, there is no single overall best
/// implementation. Therefore, we've added the <c>Open</c> method, to allow Lucene to choose the
/// best FSDirectory implementation given your environment, and the known limitations of each
/// implementation. For users who have no reason to prefer a specific implementation, it's best to
/// simply use <c>Open</c>. For all others, you should instantiate the desired implementation
/// directly.
/// </para>
/// <para>
/// <b>NOTE:</b> Accessing one of the above subclasses either directly or indirectly from a thread
/// while it's interrupted can close the underlying channel immediately if at the same time the
/// thread is blocked on IO. The channel will remain closed and subsequent access to the index will
/// throw a <c>ClosedChannelException</c>. Applications using <c>ThreadWrapper.Interrupt()</c> or <c>Future.Cancel(bool)</c> should use the slower legacy <c>RAFDirectory</c> from the <c>misc</c>
/// Lucene module instead.
/// </para>
/// <para>
/// The locking implementation is by default <see cref="NativeFSLockFactory"/>, but can be changed by
/// passing in a custom <see cref="LockFactory"/> instance.
/// </para>
/// </summary>
/// <seealso cref="Directory"/>
public abstract class FSDirectory : BaseDirectory
{
    // The underlying filesystem directory
    protected readonly FileSystemInfo directory;
    /// <summary>
    /// Maps files that we are trying to delete (or we tried already but failed) before attempting to
    /// delete that key.
    /// </summary>
    private readonly ConcurrentHashSet<string> pendingDeletes = new ConcurrentHashSet<string>();
    private readonly AtomicInt32 opsSinceLastDelete = new AtomicInt32();
    /// <summary>
    /// Used to generate temp file names in <see cref="CreateTempOutput"/>.
    /// </summary>
    private readonly AtomicInt64 nextTempFileCounter = new AtomicInt64();
    /// <summary>
    /// <para>
    /// Create a new FSDirectory for the named location (ctor for subclasses). The directory is created
    /// at the named location if it does not yet exist.
    /// </para>
    /// <para>
    /// <c>FSDirectory</c> resolves the given Path to a canonical / real path to ensure it can
    /// correctly lock the index directory and no other process can interfere with changing possible
    /// symlinks to the index directory inbetween. If you want to use symlinks and change them
    /// dynamically, close all <c>IndexWriters</c> and create a new <c>FSDirectory</c> instance.
    /// </para>
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <param name="lockFactory">the lock factory to use, or null for the default (<see cref="NativeFSLockFactory"/>);</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    protected FSDirectory(FileSystemInfo path, LockFactory lockFactory) : base(lockFactory)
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
    /// <para>
    /// Creates an FSDirectory instance, trying to pick the best implementation given the current
    /// environment. The directory returned uses the <see cref="NativeFSLockFactory"/>. The directory is
    /// created at the named location if it does not yet exist.
    /// </para>
    /// <para>
    /// <c>FSDirectory</c> resolves the given Path when calling this method to a canonical / real
    /// path to ensure it can correctly lock the index directory and no other process can interfere
    /// with changing possible symlinks to the index directory inbetween. If you want to use symlinks
    /// and change them dynamically, close all <c>IndexWriters</c> and create a new <c>FSDirectory</c> instance.
    /// </para>
    /// <para>
    /// Currently this returns <see cref="MMapDirectory"/> for Linux, MacOSX, Solaris, and Windows 64-bit
    /// JREs, and <see cref="NIOFSDirectory"/> for other JREs. It is highly recommended that you consult the
    /// implementation's documentation for your platform before using this method.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: this method may suddenly change which implementation is returned from release
    /// to release, in the event that higher performance defaults become possible; if the precise
    /// implementation is important to your application, please instantiate it directly, instead. For
    /// optimal performance you should consider using <see cref="MMapDirectory"/> on 64 bit JVMs.
    /// </para>
    /// <para>
    /// See above
    /// </para>
    /// </summary>
    public static FSDirectory Open(FileSystemInfo path)
    {
        return Open(path, FSLockFactory.Default);
    }

    /// <summary>
    /// Just like <see cref="Open(FileSystemInfo)"/>, but allows you to also specify a custom <see cref="LockFactory"/>.
    /// </summary>
    public static FSDirectory Open(FileSystemInfo path, LockFactory lockFactory)
    {
        if (Constants.JreIs64bit)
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
    public static string[] ListAll(FileSystemInfo dir)
    {
        return ListAll(dir, null);
    }

    private static string[] ListAll(FileSystemInfo dir, IReadOnlyCollection<string> skipNames)
    {
        IList<string> entries = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (FileSystemInfo path in stream)
            {
                string name = path.GetFileName().ToString();
                if (skipNames == null || skipNames.Contains(name) == false)
                {
                    entries.Add(name);
                }
            }
        }

        string[] array = entries.ToArray();
        // Directory.listAll javadocs state that we sort the results here, so we don't let filesystem
        // specifics leak out of this abstraction:
        Arrays.Sort(array);
        return array;
    }

    public override string[] ListAll()
    {
        EnsureOpen();
        return ListAll(directory, pendingDeletes);
    }

    public override long GetFileLength(string name)
    {
        EnsureOpen();
        if (pendingDeletes.Contains(name))
        {
            throw new FileNotFoundException("file \"" + name + "\" is pending delete");
        }

        return Files.GetSize(directory.Resolve(name));
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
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

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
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

                return new FSIndexOutput(this, name, OpenOption.Write, OpenOption.CreateNew);
            }
            catch (FileAlreadyExistsException)
            {
            }
        }
    }

    protected virtual void EnsureCanRead(string name)
    {
        if (pendingDeletes.Contains(name))
        {
            throw new FileNotFoundException("file \"" + name + "\" is pending delete and cannot be opened for read");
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
            throw new FileNotFoundException("file \"" + source + "\" is pending delete and cannot be moved");
        }

        MaybeDeletePendingFiles();
        if (pendingDeletes.TryRemove(dest))
        {
            // try again to delete it - this is the best effort
            PrivateDeleteFile(dest, true);
            // watch out if the delete fails, it's back in here
            pendingDeletes.TryRemove(dest);
        }

        Files.Move(directory.Resolve(source), directory.Resolve(dest), StandardCopyOption.AtomicMove);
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
    public virtual FileSystemInfo Directory
    {
        get
        {
            EnsureOpen();
            return directory;
        }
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
            throw new FileNotFoundException("file \"" + name + "\" is already pending delete");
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
            if (pendingDeletes.IsEmpty == false)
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
        if (pendingDeletes.IsEmpty == false)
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
        catch (FileNotFoundException)
        {
            // We were asked to delete a non-existent file:
            pendingDeletes.TryRemove(name);
            if (isPendingDelete && Constants.Windows)
            {
            }
            else
            {
                throw;
            }
        }
        catch (IOException)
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
        /// We set the chunk size to 8192 bytes as the maximum I/O unit. Under the hood, <c>java.nio.channels.FileChannel.Write</c> with a heap ByteBuffer allocates a thread-local
        /// temporary direct ByteBuffer and copies data into it before issuing the native write. Capping
        /// the chunk size prevents bloating that native buffer, which is cached per-thread and reused
        /// across writes.
        /// </summary>
        internal static readonly int ChunkSize = 8192;
        public FSIndexOutput(FSDirectory pclass, string name) : this(pclass, name, OpenOption.Write, OpenOption.CreateNew)
        {
        }

        internal FSIndexOutput(FSDirectory pclass, string name, params OpenOption[] options) : base("FSIndexOutput(path=\"" + pclass.directory.Resolve(name) + "\")", name, new AnonymousFilterOutputStream(Files.NewOutputStream(pclass.directory.Resolve(name), options)), ChunkSize)
        {
        }

        private sealed class AnonymousFilterOutputStream : FilterOutputStream
        {
            public AnonymousFilterOutputStream(Stream v) : base(v)
            {
            }

            // This implementation ensures, that we never write more than ChunkSize bytes:
            public override void Write(byte[] b, int offset, int length)
            {
                while (length > 0)
                {
                    int chunk = Math.Min(length, ChunkSize);
                    @out.Write(b, offset, chunk);
                    length -= chunk;
                    offset += chunk;
                }
            }
        }
    }

    public override ISet<string> GetPendingDeletions()
    {
        lock (this)
        {
            DeletePendingFiles();
            if (pendingDeletes.IsEmpty)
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
