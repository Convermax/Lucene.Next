using Org.Apache.Lucene.Index;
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
public sealed class ByteBuffersDirectory : BaseDirectory
{
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OUTPUT_AS_MANY_BUFFERS = ((fileName, output) =>
    {
        ByteBuffersDataInput dataInput = output.ToDataInput();
        string inputName = String.Format(Locale.ROOT, "%s (file=%s, buffers=%s)", typeof(ByteBuffersIndexInput).GetSimpleName(), fileName, dataInput.ToString());
        return new ByteBuffersIndexInput(dataInput, inputName);
    });
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OUTPUT_AS_ONE_BUFFER = ((fileName, output) =>
    {
        ByteBuffersDataInput dataInput = new ByteBuffersDataInput(Arrays.AsList(ByteBuffer.Wrap(output.ToArrayCopy()).Order(ByteOrder.LITTLE_ENDIAN)));
        string inputName = String.Format(Locale.ROOT, "%s (file=%s, buffers=%s)", typeof(ByteBuffersIndexInput).GetSimpleName(), fileName, dataInput.ToString());
        return new ByteBuffersIndexInput(dataInput, inputName);
    });
    public static readonly Func<string, ByteBuffersDataOutput, IndexInput> OUTPUT_AS_BYTE_ARRAY = OUTPUT_AS_ONE_BUFFER;
    private readonly Func<string, string> tempFileName = new AnonymousFunc();
    private sealed class AnonymousFunc : Func<string, string>
    {
        private readonly AtomicInt64 counter = new AtomicInt64();
        public string Apply(string suffix)
        {
            return suffix + "_" + Convert.ToString(counter.GetAndIncrement(), Character.MAX_RADIX);
        }
    }

    private readonly ConcurrentDictionary<string, FileEntry> files = new ConcurrentDictionary();
    /// <summary>
    /// Conversion between a buffered index output and the corresponding index input for a given file.
    /// </summary>
    private readonly Func<string, ByteBuffersDataOutput, IndexInput> outputToInput;
    /// <summary>
    /// A supplier of {@link ByteBuffersDataOutput} instances used to buffer up the content of written
    /// files.
    /// </summary>
    private readonly Func<ByteBuffersDataOutput> bbOutputSupplier;
    public ByteBuffersDirectory() : this(new SingleInstanceLockFactory())
    {
    }

    public ByteBuffersDirectory(LockFactory lockFactory) : this(lockFactory, ByteBuffersDataOutput.New(), OUTPUT_AS_MANY_BUFFERS)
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
        return files.KeySet().Stream().Sorted().ToArray<String[]>();
    }

    public override void DeleteFile(string name)
    {
        EnsureOpen();
        FileEntry removed = files.Remove(name);
        if (removed == null)
        {
            throw new System.IO.FileNotFoundException(name);
        }
    }

    public override long FileLength(string name)
    {
        EnsureOpen();
        FileEntry file = files[name];
        if (file == null)
        {
            throw new System.IO.FileNotFoundException(name);
        }

        return file.Length();
    }

    public bool FileExists(string name)
    {
        EnsureOpen();
        FileEntry file = files[name];
        return file != null;
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        EnsureOpen();
        FileEntry e = new FileEntry(name);
        if (files.PutIfAbsent(name, e) != null)
        {
            throw new FileAlreadyExistsException("File already exists: " + name);
        }

        return e.CreateOutput(outputToInput);
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Org.Apache.Lucene.Store.IOContext context)
    {
        EnsureOpen();
        while (true)
        {
            string name = IndexFileNames.SegmentFileName(prefix, tempFileName.Apply(suffix), "tmp");
            FileEntry e = new FileEntry(name);
            if (files.PutIfAbsent(name, e) == null)
            {
                return e.CreateOutput(outputToInput);
            }
        }
    }

    public override void Rename(string source, string dest)
    {
        EnsureOpen();
        FileEntry file = files[source];
        if (file == null)
        {
            throw new System.IO.FileNotFoundException(source);
        }

        if (files.PutIfAbsent(dest, file) != null)
        {
            throw new FileAlreadyExistsException(dest);
        }

        if (!files.Remove(source, file))
        {
            throw new InvalidOperationException("File was unexpectedly replaced: " + source);
        }

        files.Remove(source);
    }

    public override void Sync(Collection<string> names)
    {
        EnsureOpen();
    }

    public override void SyncMetaData()
    {
        EnsureOpen();
    }

    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        EnsureOpen();
        FileEntry e = files[name];
        if (e == null)
        {
            throw new System.IO.FileNotFoundException(name);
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

    public override HashSet<string> GetPendingDeletions()
    {
        return Collections.EmptySet();
    }

    private sealed class FileEntry
    {
        private readonly string fileName;
        private volatile IndexInput content;
        private volatile long cachedLength;
        public FileEntry(string name)
        {
            this.fileName = name;
        }

        public long Length()
        {
            // We return 0 length until the IndexOutput is closed and flushed.
            return cachedLength;
        }

        public IndexInput OpenInput()
        {
            IndexInput local = this.content;
            if (local == null)
            {
                throw new UnauthorizedAccessException("Can't open a file still open for writing: " + fileName);
            }

            return local.Clone();
        }

        internal Org.Apache.Lucene.Store.IndexOutput CreateOutput(Func<string, ByteBuffersDataOutput, IndexInput> outputToInput)
        {
            if (content != null)
            {
                throw new System.IO.IOException("Can only write to a file once: " + fileName);
            }

            string clazzName = typeof(ByteBuffersDirectory).GetSimpleName();
            string outputName = String.Format(Locale.ROOT, "%s output (file=%s)", clazzName, fileName);
            return new ByteBuffersIndexOutput(this.pclass.bbOutputSupplier.Get(), outputName, fileName, new CRC32(), ((output) =>
            {
                content = outputToInput.Apply(fileName, output);
                cachedLength = output.Count();
            }));
        }

        private readonly ByteBuffersDirectory pclass;
    }
}
