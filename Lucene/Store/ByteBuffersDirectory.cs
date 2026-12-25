using System.Collections.Concurrent;
using Lucene.Index;

namespace Lucene.Store;

/// <summary>
/// <para>
/// A <see cref="ByteBuffer"/>-based <see cref="Directory"/> implementation that can be used to store index files
/// on the heap.
/// </para>
/// <para>
/// Important: Note that <see cref="MMapDirectory"/> is nearly always a better choice as it uses OS
/// caches more effectively (through memory-mapped buffers). A heap-based directory like this one can
/// have the advantage in case of ephemeral, small, short-lived indexes when disk syncs provide an
/// additional overhead.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class ByteBuffersDirectory : BaseDirectory
{
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OutputAsManyBuffers = (fileName, output) =>
    {
        ByteBuffersDataInput dataInput = output.ToDataInput();
        string inputName = String.Format(Locale.Root, "{0} (file={1}, buffers={2})", nameof(ByteBuffersIndexInput), fileName, dataInput.ToString());
        return new ByteBuffersIndexInput(dataInput, inputName);
    };
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OutputAsOneBuffer = (fileName, output) =>
    {
        ByteBuffersDataInput dataInput = new ByteBuffersDataInput(Arrays.AsList(ByteBuffer.Wrap(output.ToArrayCopy()).Order(ByteOrder.LittleEndian)));
        string inputName = String.Format(Locale.Root, "{0} (file={1}, buffers={2})", nameof(ByteBuffersIndexInput), fileName, dataInput.ToString());
        return new ByteBuffersIndexInput(dataInput, inputName);
    };
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OutputAsByteArray = OutputAsOneBuffer;
    private readonly Func<string, string> tempFileName = new AnonymousFunc().Apply;
    private sealed class AnonymousFunc
    {
        private readonly AtomicInt64 counter = new AtomicInt64();
        public string Apply(string suffix)
        {
            return suffix + "_" + LongUtils.ToString(counter.GetAndIncrement(), Character.MaxRadix);
        }
    }

    private readonly ConcurrentDictionary<string, FileEntry> files = new ConcurrentDictionary<string, FileEntry>();
    /// <summary>
    /// Conversion between a buffered index output and the corresponding index input for a given file.
    /// </summary>
    private readonly Func<string, ByteBuffersDataOutput, IndexInput> outputToInput;
    /// <summary>
    /// A supplier of <see cref="ByteBuffersDataOutput"/> instances used to buffer up the content of written
    /// files.
    /// </summary>
    private readonly Func<ByteBuffersDataOutput> bbOutputSupplier;
    public ByteBuffersDirectory() : this(new SingleInstanceLockFactory())
    {
    }

    public ByteBuffersDirectory(LockFactory lockFactory) : this(lockFactory, () => new ByteBuffersDataOutput(), OutputAsManyBuffers)
    {
    }

    public ByteBuffersDirectory(LockFactory factory, Func<ByteBuffersDataOutput> bbOutputSupplier, Func<string, ByteBuffersDataOutput, IndexInput> outputToInput) : base(factory)
    {
        this.outputToInput = Objects.RequireNonNull(outputToInput);
        this.bbOutputSupplier = Objects.RequireNonNull(bbOutputSupplier);
    }

    public override string[] ListAll()
    {
        EnsureOpen();
        return files.Keys.Stream().Sorted().ToArray();
    }

    public override void DeleteFile(string name)
    {
        EnsureOpen();
        FileEntry removed = files.RemoveAt(name);
        if (removed == null)
        {
            throw new FileNotFoundException(name);
        }
    }

    public override long GetFileLength(string name)
    {
        EnsureOpen();
        if (!files.TryGetValue(name, out FileEntry? file))
        {
            throw new FileNotFoundException(name);
        }

        return file.Length;
    }

    public bool FileExists(string name)
    {
        EnsureOpen();
        return files.TryGetValue(name, out FileEntry? file);
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        EnsureOpen();
        FileEntry e = new FileEntry(name, this);
        if (files.PutIfAbsent(name, e) != null)
        {
            throw new FileAlreadyExistsException("File already exists: " + name);
        }

        return e.CreateOutput(outputToInput);
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        EnsureOpen();
        while (true)
        {
            string name = IndexFileNames.SegmentFileName(prefix, tempFileName.Apply(suffix), "tmp");
            FileEntry e = new FileEntry(name, this);
            if (files.PutIfAbsent(name, e) == null)
            {
                return e.CreateOutput(outputToInput);
            }
        }
    }

    public override void Rename(string source, string dest)
    {
        EnsureOpen();
        FileEntry file = files.GetValueOrDefault(source);
        if (file == null)
        {
            throw new FileNotFoundException(source);
        }

        if (files.PutIfAbsent(dest, file) != null)
        {
            throw new FileAlreadyExistsException(dest);
        }

        if (!files.Remove(source, out file))
        {
            throw new InvalidOperationException("File was unexpectedly replaced: " + source);
        }

        files.RemoveAt(source);
    }

    public override void Sync(ICollection<string> names)
    {
        EnsureOpen();
    }

    public override void SyncMetaData()
    {
        EnsureOpen();
    }

    public override IndexInput OpenInput(string name, IOContext context)
    {
        EnsureOpen();
        FileEntry? e = files.GetValueOrDefault(name);
        if (e == null)
        {
            throw new FileNotFoundException(name);
        }
        else
        {
            return e.OpenInput();
        }
    }

    public override void Dispose()
    {
        isOpen = false;
        files.Clear();
    }

    public override ISet<string> GetPendingDeletions()
    {
        return Collections.EmptySet<string>();
    }

    private sealed class FileEntry
    {
        private readonly string fileName;
        private volatile IndexInput content;
        private/*volatile*/ long cachedLength;
        public FileEntry(string name, ByteBuffersDirectory pclass)
        {
            this.fileName = name;
            this.pclass = pclass;
        }

        public long Length
        {
            get
            {
                // We return 0 length until the IndexOutput is closed and flushed.
                return Volatile.Read(ref cachedLength);
            }
        }

        public IndexInput OpenInput()
        {
            IndexInput local = this.content;
            if (local == null)
            {
                throw new AccessDeniedException("Can't open a file still open for writing: " + fileName);
            }

            return local.Clone();
        }

        internal IndexOutput CreateOutput(Func<string, ByteBuffersDataOutput, IndexInput> outputToInput)
        {
            if (content != null)
            {
                throw new IOException("Can only write to a file once: " + fileName);
            }

            string clazzName = nameof(ByteBuffersDirectory);
            string outputName = String.Format(Locale.Root, "{0} output (file={1})", clazzName, fileName);
            return new ByteBuffersIndexOutput(this.pclass.bbOutputSupplier(), outputName, fileName, new CRC32(), (output) =>
            {
                content = outputToInput.Apply(fileName, output);
                Volatile.Write(ref cachedLength, output.Count);
            });
        }

        private readonly ByteBuffersDirectory pclass;
    }
}
