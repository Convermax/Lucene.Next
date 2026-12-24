using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Misc.Store;

/// <summary>
/// <para>
/// A straightforward implementation of <see cref="FSDirectory"/> using java.io.RandomAccessFile. However,
/// this class has poor concurrent performance (multiple threads will bottleneck) as it synchronizes
/// when multiple threads read from the same file. It's usually better to use <see cref="NIOFSDirectory"/>
/// or <see cref="MMapDirectory"/> instead.
/// </para>
/// <para>
/// NOTE: Because this uses RandomAccessFile, it will generally not work with non-default
/// filesystem providers. It is only provided for applications that relied on the fact that
/// RandomAccessFile's IO was not interruptible.
/// </para>
/// </summary>
[SuppressForbidden(reason: "java.io.File: RAFDirectory is legacy API")]
public class RAFDirectory : FSDirectory
{
    /// <summary>
    /// Create a new RAFDirectory for the named location. The directory is created at the named
    /// location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public RAFDirectory(System.IO.DirectoryInfo path, LockFactory lockFactory) : base(path, lockFactory)
    {
        // throw exception if we can't get a File
        path.ToFile();
    }

    /// <summary>
    /// Create a new RAFDirectory for the named location and <c>FSLockFactory.GetDefault()</c>. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public RAFDirectory(System.IO.DirectoryInfo path) : this(path, FSLockFactory.GetDefault())
    {
    }

    /// <summary>
    /// Creates an IndexInput for the file with the given name.
    /// </summary>
    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        File path = directory.Resolve(name).ToFile();
        RandomAccessFile raf = new RandomAccessFile(path, "r");
        return new RAFIndexInput("SimpleFSIndexInput(path=\"" + path.GetPath() + "\")", raf, context);
    }

    /// <summary>
    /// Reads bytes with <c>RandomAccessFile.Seek(long)</c> followed by <c>RandomAccessFile.Read(byte[], int, int)</c>.
    /// </summary>
    [SuppressForbidden(reason: "java.io.File: RAFDirectory is legacy API")]
    internal sealed class RAFIndexInput : BufferedIndexInput
    {
        /// <summary>
        /// The maximum chunk size is 8192 bytes, because <c>RandomAccessFile</c> mallocs a native
        /// buffer outside of stack if the read buffer size is larger.
        /// </summary>
        private static readonly int CHUNK_SIZE = 8192;
        /// <summary>
        /// the file channel we will read from
        /// </summary>
        protected readonly RandomAccessFile file;
        /// <summary>
        /// is this instance a clone and hence does not own the file to close it
        /// </summary>
        internal bool isClone = false;
        /// <summary>
        /// start offset: non-zero in the slice case
        /// </summary>
        protected readonly long off;
        /// <summary>
        /// end offset (start+length)
        /// </summary>
        protected readonly long end;
        public RAFIndexInput(string resourceDesc, RandomAccessFile file, Lucene.Store.IOContext context) : base(resourceDesc, context)
        {
            this.file = file;
            this.off = 0L;
            this.end = file.Length();
        }

        public RAFIndexInput(string resourceDesc, RandomAccessFile file, long off, long length, int bufferSize) : base(resourceDesc, bufferSize)
        {
            this.file = file;
            this.off = off;
            this.end = off + length;
            this.isClone = true;
        }

        public override void Dispose()
        {
            if (!isClone)
            {
                file.Dispose();
            }
        }

        public override RAFIndexInput Clone()
        {
            RAFIndexInput clone = (RAFIndexInput)(base.Clone());
            clone.isClone = true;
            return clone;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            if ((length | offset) < 0 || length > this.Length() - offset)
            {
                throw new ArgumentException("slice() " + sliceDescription + " out of bounds: " + this);
            }

            return new RAFIndexInput(sliceDescription, file, off + offset, length, GetBufferSize());
        }

        public override long Length()
        {
            return end - off;
        }

        /// <summary>
        /// IndexInput methods
        /// </summary>
        protected override void ReadInternal(ByteBuffer b)
        {
            lock (file)
            {
                long position = off + GetFilePointer();
                file.Seek(position);
                if (position + b.Remaining() > end)
                {
                    throw new System.IO.EndOfStreamException("read past EOF: " + this);
                }

                try
                {
                    while (b.HasRemaining())
                    {
                        int toRead = Math.Min(CHUNK_SIZE, b.Remaining());
                        int i = file.Read(b.Array(), b.Position(), toRead);
                        if (i < 0)
                        {
                            // be defensive here, even though we checked before hand, something could have changed
                            throw new System.IO.EndOfStreamException("read past EOF: " + this + " off: " + b.Position() + " len: " + b.Remaining() + " chunkLen: " + toRead + " end: " + end);
                        }

                        if (Asserts.Enabled && !(i > 0))
                            throw new InvalidOperationException("RandomAccessFile.read with non zero-length toRead must always read at least one byte");
                        b.Position(b.Position() + i);
                    }
                }
                catch (System.IO.IOException ioe)
                {
                    throw new System.IO.IOException(ioe.GetMessage() + ": " + this, ioe);
                }
            }
        }

        protected override void SeekInternal(long pos)
        {
            if (pos > Length())
            {
                throw new System.IO.EndOfStreamException("read past EOF: pos=" + pos + " vs length=" + Length() + ": " + this);
            }
        }

        internal bool IsFDValid()
        {
            return file.GetFD().Valid();
        }
    }
}
