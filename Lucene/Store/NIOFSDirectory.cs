using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// An <see cref="FSDirectory"/> implementation that uses java.nio's FileChannel's positional read, which
/// allows multiple threads to read from the same file without synchronizing.
/// </para>
/// <para>
/// This class only uses FileChannel when reading; writing is achieved with <see cref="Lucene.Store.FSDirectory.FSIndexOutput"/>.
/// </para>
/// <para>
/// <b>NOTE</b>: NIOFSDirectory is not recommended on Windows because of a bug in how
/// FileChannel.read is implemented in Sun's JRE. Inside of the implementation the position is
/// apparently synchronized. See <see href="https://bugs.java.com/bugdatabase/view_bug?bug_id=6265734">here</see> for details.
/// </para>
/// <para>
/// <b>NOTE:</b> Accessing this class either directly or indirectly from a thread while it's
/// interrupted can close the underlying file descriptor immediately if at the same time the thread
/// is blocked on IO. The file descriptor will remain closed and subsequent access to <see cref="NIOFSDirectory"/> will throw a <c>ClosedChannelException</c>. If your application uses either
/// <c>ThreadWrapper.Interrupt()</c> or <c>Future.Cancel(bool)</c> you should use the legacy <c>RAFDirectory</c> from the Lucene <c>misc</c> module in favor of <see cref="NIOFSDirectory"/>.
/// </para>
/// </summary>
public class NIOFSDirectory : FSDirectory
{
    /// <summary>
    /// Create a new NIOFSDirectory for the named location. The directory is created at the named
    /// location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public NIOFSDirectory(FileSystemInfo path, LockFactory lockFactory) : base(path, lockFactory)
    {
    }

    /// <summary>
    /// Create a new NIOFSDirectory for the named location and <see cref="FSLockFactory.GetDefault()"/>. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public NIOFSDirectory(FileSystemInfo path) : this(path, FSLockFactory.GetDefault())
    {
    }

    public override IndexInput OpenInput(string name, IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        FileSystemInfo path = GetDirectory().Resolve(name);
        FileChannel fc = FileChannel.Open(path, OpenOption.READ);
        try
        {
            return new NIOFSIndexInput("NIOFSIndexInput(path=\"" + path + "\")", fc, context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, fc);
            throw;
        }
    }

    /// <summary>
    /// Reads bytes with <c>FileChannel.Read(ByteBuffer, long)</c>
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
        internal readonly FileChannel channel;
        /// <summary>
        /// is this instance a clone and hence does not own the file to close it
        /// </summary>
        internal bool isClone = false;
        /// <summary>
        /// start offset: non-zero in the slice case
        /// </summary>
        internal readonly long off;
        /// <summary>
        /// end offset (start+length)
        /// </summary>
        internal readonly long end;
        public NIOFSIndexInput(string resourceDesc, FileChannel fc, IOContext context) : base(resourceDesc, context)
        {
            this.channel = fc;
            this.off = 0L;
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
            NIOFSIndexInput clone = (NIOFSIndexInput)base.Clone();
            clone.isClone = true;
            return clone;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            if ((length | offset) < 0 || length > this.Length() - offset)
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
            if (pos + b.Remaining > end)
            {
                throw new EndOfStreamException("read past EOF: " + this);
            }

            try
            {
                int readLength = b.Remaining;
                while (readLength > 0)
                {
                    int toRead = Math.Min(CHUNK_SIZE, readLength);
                    b.Limit = b.Position + toRead;
                    if (Asserts.Enabled && !(b.Remaining == toRead))
                        throw new InvalidOperationException("b.Remaining()==toRead");
                    int i = channel.Read(b, pos);
                    if (i < 0)
                    {
                        // be defensive here, even though we checked before hand, something could have changed
                        throw new EndOfStreamException("read past EOF: " + this + " buffer: " + b + " chunkLen: " + toRead + " end: " + end);
                    }

                    if (Asserts.Enabled && !(i > 0))
                        throw new InvalidOperationException("FileChannel.read with non zero-length bb.remaining() must always read at least " + "one byte (FileChannel is in blocking mode, see spec of ReadableByteChannel)");
                    pos += i;
                    readLength -= i;
                }

                if (Asserts.Enabled && !(readLength == 0))
                    throw new InvalidOperationException("readLength==0");
            }
            catch (IOException ioe)
            {
                throw new IOException(ioe.GetMessage() + ": " + this, ioe);
            }
        }

        protected override void SeekInternal(long pos)
        {
            if (pos > Length())
            {
                throw new EndOfStreamException("read past EOF: pos=" + pos + " vs length=" + Length() + ": " + this);
            }
        }
    }
}
