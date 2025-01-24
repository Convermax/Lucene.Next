using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
public class NIOFSDirectory : FSDirectory
{
    /// <summary>
    /// Create a new NIOFSDirectory for the named location. The directory is created at the named
    /// location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public NIOFSDirectory(System.IO.DirectoryInfo path, LockFactory lockFactory) : base(path, lockFactory)
    {
    }

    /// <summary>
    /// Create a new NIOFSDirectory for the named location and {@link FSLockFactory#getDefault()}. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public NIOFSDirectory(System.IO.DirectoryInfo path) : this(path, FSLockFactory.GetDefault())
    {
    }

    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        System.IO.DirectoryInfo path = GetDirectory().Resolve(name);
        FileChannel fc = FileChannel.Open(path, StandardOpenOption.READ);
        bool success = false;
        try
        {
            NIOFSIndexInput indexInput = new NIOFSIndexInput("NIOFSIndexInput(path=\"" + path + "\")", fc, context);
            success = true;
            return indexInput;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(fc);
            }
        }
    }

    /// <summary>
    /// Reads bytes with {@link FileChannel#read(ByteBuffer, long)}
    /// </summary>
    internal sealed class NIOFSIndexInput : BufferedIndexInput
    {
        /// <summary>
        /// The maximum chunk size for reads of 16384 bytes.
        /// </summary>
        private static readonly int CHUNK_SIZE = 16384;
        /// <summary>
        /// the file channel we will read from
        /// </summary>
        protected readonly FileChannel channel;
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
        public NIOFSIndexInput(string resourceDesc, FileChannel fc, Org.Apache.Lucene.Store.IOContext context) : base(resourceDesc, context)
        {
            this.channel = fc;
            this.off = 0;
            this.end = fc.Count();
        }

        public NIOFSIndexInput(string resourceDesc, FileChannel fc, long off, long length, int bufferSize) : base(resourceDesc, bufferSize)
        {
            this.channel = fc;
            this.off = off;
            this.end = off + length;
            this.isClone = true;
        }

        public override void Dispose()
        {
            if (!isClone)
            {
                channel.Dispose();
            }
        }

        public override NIOFSIndexInput Clone()
        {
            NIOFSIndexInput clone = (NIOFSIndexInput)(base.Clone());
            clone.isClone = true;
            return clone;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            if (offset < 0 || length < 0 || offset + length > this.Length())
            {
                throw new ArgumentException("slice() " + sliceDescription + " out of bounds: offset=" + offset + ",length=" + length + ",fileLength=" + this.Length() + ": " + this);
            }

            return new NIOFSIndexInput(GetFullSliceDescription(sliceDescription), channel, off + offset, length, GetBufferSize());
        }

        public override long Length()
        {
            return end - off;
        }

        protected override void ReadInternal(ByteBuffer b)
        {
            long pos = GetFilePointer() + off;
            if (pos + b.Remaining() > end)
            {
                throw new System.IO.EndOfStreamException("read past EOF: " + this);
            }

            try
            {
                int readLength = b.Remaining();
                while (readLength > 0)
                {
                    int toRead = Math.Min(CHUNK_SIZE, readLength);
                    b.Limit(b.Position() + toRead);
                    if (!(b.Remaining() == toRead))
                        throw new InvalidOperationException();
                    int i = channel.Read(b, pos);
                    if (i < 0)
                    {
                        // be defensive here, even though we checked before hand, something could have changed
                        throw new System.IO.EndOfStreamException("read past EOF: " + this + " buffer: " + b + " chunkLen: " + toRead + " end: " + end);
                    }

                    if (!(i > 0))
                        throw new InvalidOperationException("FileChannel.read with non zero-length bb.remaining() must always read at least " + "one byte (FileChannel is in blocking mode, see spec of ReadableByteChannel)");
                    pos += i;
                    readLength -= i;
                }

                if (!(readLength == 0))
                    throw new InvalidOperationException();
            }
            catch (System.IO.IOException ioe)
            {
                throw new System.IO.IOException(ioe.GetMessage() + ": " + this, ioe);
            }
        }

        protected override void SeekInternal(long pos)
        {
            if (pos > Length())
            {
                throw new System.IO.EndOfStreamException("read past EOF: pos=" + pos + " vs length=" + Length() + ": " + this);
            }
        }
    }
}
