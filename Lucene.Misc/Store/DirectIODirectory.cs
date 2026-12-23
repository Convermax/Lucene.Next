using Lucene.Store;
using static Lucene.Store.IOContext;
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
using Lucene.Store;

namespace Lucene.Misc.Store;
public class DirectIODirectory : FilterDirectory
{
    /// <summary>
    /// Default buffer size before writing to disk (256 KB); larger means less IO load but more RAM and
    /// direct buffer storage space consumed during merging.
    /// </summary>
    public static readonly int DEFAULT_MERGE_BUFFER_SIZE = 256 * 1024;
    /// <summary>
    /// Default min expected merge size before direct IO is used (10 MB):
    /// </summary>
    public static readonly long DEFAULT_MIN_BYTES_DIRECT = 10 * 1024 * 1024;
    private readonly int blockSize, mergeBufferSize;
    private readonly long minBytesDirect;
    internal volatile bool isOpen = true;
    /// <summary>
    /// Reference to {@code com.sun.nio.file.ExtendedOpenOption.DIRECT} by reflective class and enum
    /// lookup. There are two reasons for using this instead of directly referencing
    /// ExtendedOpenOption.DIRECT:
    /// 
    /// <ol>
    ///   <li>ExtendedOpenOption.DIRECT is OpenJDK's internal proprietary API. This API causes
    ///       un-suppressible(?) warning to be emitted when compiling with --release flag and value N,
    ///       where N is smaller than the version of javac used for compilation. For details, please
    ///       refer to https://bugs.java.com/bugdatabase/view_bug.do?bug_id=JDK-8259039.
    ///   <li>It is possible that Lucene is run using JDK that does not support
    ///       ExtendedOpenOption.DIRECT. In such a case, dynamic lookup allows us to bail out with
    ///       UnsupportedOperationException with meaningful error message.
    /// </ol>
    /// 
    /// <p>This reference is {@code null}, if the JDK does not support direct I/O.
    /// </summary>
     // visible for test
    internal static readonly OpenOption? ExtendedOpenOption_DIRECT;
    static DirectIODirectory()
    {
        OpenOption? option;
        try
        {
            Type clazz = Class.ForName("com.sun.nio.file.ExtendedOpenOption").AsSubclass(typeof(OpenOption));
            option = DummyArrays.Stream(clazz.GetEnumConstants()).Filter(((e) => e.ToString().EqualsIgnoreCase("DIRECT"))).FindFirst().OrElse(null);
        }
        catch (Exception _)
        {
            option = null;
        }

        ExtendedOpenOption_DIRECT = option;
    }

    /// <summary>
    /// Create a new DirectIODirectory for the named location.
    /// </summary>
    /// <param name = "delegate">Directory for non-merges, also used as reference to file system path.</param>
    /// <param name = "mergeBufferSize">Size of buffer to use for merging.</param>
    /// <param name = "minBytesDirect">Merges, or files to be opened for reading, smaller than this will not use
    ///     direct IO. See {@link #DEFAULT_MIN_BYTES_DIRECT} and {@link #useDirectIO}.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public DirectIODirectory(FSDirectory @delegate, int mergeBufferSize, long minBytesDirect) : base(@delegate)
    {
        this.blockSize = checked((int)(Files.GetFileStore(@delegate.GetDirectory()).GetBlockSize()));
        this.mergeBufferSize = mergeBufferSize;
        this.minBytesDirect = minBytesDirect;
    }

    /// <summary>
    /// Create a new DirectIODirectory for the named location.
    /// </summary>
    /// <param name = "delegate">Directory for non-merges, also used as reference to file system path.</param>
    /// <exception cref = "IOException">If there is a low-level I/O error</exception>
    public DirectIODirectory(FSDirectory @delegate) : this(@delegate, DEFAULT_MERGE_BUFFER_SIZE, DEFAULT_MIN_BYTES_DIRECT)
    {
    }

    /// <summary>
    /// </summary>
    /// <returns>the underlying file system directory</returns>
    public virtual System.IO.FileSystemInfo GetDirectory()
    {
        return ((FSDirectory)(@in)).GetDirectory();
    }

    public override void EnsureOpen()
    {
        if (!isOpen)
        {
            throw new ObjectDisposedException("this Directory is closed");
        }
    }

    /// <summary>
    /// Determines if direct IO should be used for a file. By default this tests if it is a merge
    /// context and if the merge, when its size is known, or the file length exceeds the minimum size
    /// (see {@link #DEFAULT_MIN_BYTES_DIRECT}). Subclasses may override method to enforce direct IO
    /// for specific file types.
    /// </summary>
    /// <param name = "name">file name (unused by default implementation)</param>
    /// <param name = "context">information about merge size</param>
    /// <param name = "fileLength">if available, gives the file length. Will be empty when requesting an {@link
    ///     IndexOutput}.</param>
    /// <returns>{@code true} if direct IO should be used; {@code false} if input/output should be
    ///     requested from delegate directory.</returns>
    protected virtual bool UseDirectIO(string name, Lucene.Store.IOContext context, OptionalLong fileLength)
    {
        return context.context == Context.MERGE && (context.MergeInfo() == null || context.mergeInfo.estimatedMergeBytes >= minBytesDirect) && fileLength.OrElse(minBytesDirect) >= minBytesDirect;
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        if (UseDirectIO(name, context, OptionalLong.Of(FileLength(name))))
        {
            return new DirectIOIndexInput(GetDirectory().Resolve(name), blockSize, mergeBufferSize);
        }
        else
        {
            return @in.OpenInput(name, context);
        }
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        if (UseDirectIO(name, context, OptionalLong.Empty()))
        {
            return new DirectIOIndexOutput(GetDirectory().Resolve(name), name, blockSize, mergeBufferSize);
        }
        else
        {
            return @in.CreateOutput(name, context);
        }
    }

    public override void Dispose()
    {
        isOpen = false;
        base.Dispose();
    }

    private static OpenOption GetDirectOpenOption()
    {
        if (ExtendedOpenOption_DIRECT == null)
        {
            throw new NotSupportedException("com.sun.nio.file.ExtendedOpenOption.DIRECT is not available in the current JDK version.");
        }

        return ExtendedOpenOption_DIRECT.Value;
    }

    private sealed class DirectIOIndexOutput : Lucene.Store.IndexOutput
    {
        private readonly Special.ByteBuffer buffer;
        private readonly FileChannel channel;
        private readonly Checksum digest;
        private long filePos;
        private bool isOpen;
        /// <summary>
        /// Creates a new instance of DirectIOIndexOutput for writing index output with direct IO
        /// bypassing OS buffer
        /// </summary>
        /// <exception cref = "UnsupportedOperationException">if the JDK does not support Direct I/O</exception>
        /// <exception cref = "IOException">if the operating system or filesystem does not support Direct I/O or a
        ///     sufficient equivalent.</exception>
        public DirectIOIndexOutput(System.IO.DirectoryInfo path, string name, int blockSize, int bufferSize) : base("DirectIOIndexOutput(path=\"" + path.ToString() + "\")", name)
        {
            channel = FileChannel.Open(path, OpenOption.WRITE, OpenOption.CREATE_NEW, GetDirectOpenOption());
            buffer = Special.ByteBuffer.Allocate(bufferSize + blockSize - 1).AlignedSlice(blockSize);
            digest = new BufferedChecksum(new CRC32());
            isOpen = true;
        }

        public override void WriteByte(byte b)
        {
            buffer.Put(b);
            digest.Update(b);
            if (!buffer.HasRemaining)
            {
                Dump();
            }
        }

        public override void WriteBytes(byte[] src, int offset, int len)
        {
            int toWrite = len;
            while (true)
            {
                int left = buffer.Remaining;
                if (left <= toWrite)
                {
                    buffer.Put(src, offset, left);
                    digest.Update(src, offset, left);
                    toWrite -= left;
                    offset += left;
                    Dump();
                }
                else
                {
                    buffer.Put(src, offset, toWrite);
                    digest.Update(src, offset, toWrite);
                    break;
                }
            }
        }

        private void Dump()
        {
            int size = buffer.Position;
            // we need to rewind, as we have to write full blocks (we truncate file later):
            buffer.Rewind();
            channel.Write(buffer, filePos);
            filePos += size;
            buffer.Clear();
        }

        public override long GetFilePointer()
        {
            return filePos + buffer.Position;
        }

        public override long GetChecksum()
        {
            return digest.GetValue();
        }

        public override void Dispose()
        {
            if (isOpen)
            {
                isOpen = false;
                try
                {
                    Dump();
                }
                finally
                {
                    using (FileChannel ch = channel)
                    {
                        ch.Truncate(GetFilePointer());
                    }
                }
            }
        }
    }

    private sealed class DirectIOIndexInput : IndexInput
    {
        private readonly Special.ByteBuffer buffer;
        private readonly FileChannel channel;
        private readonly int blockSize;
        private readonly long offset;
        private readonly long length;
        // clones and slices are not closable
        private readonly bool isClosable;
        private bool isOpen;
        private long filePos;
        /// <summary>
        /// Creates a new instance of DirectIOIndexInput for reading index input with direct IO bypassing
        /// OS buffer
        /// </summary>
        /// <exception cref = "UnsupportedOperationException">if the JDK does not support Direct I/O</exception>
        /// <exception cref = "IOException">if the operating system or filesystem does not support support Direct I/O
        ///     or a sufficient equivalent.</exception>
        public DirectIOIndexInput(System.IO.FileSystemInfo path, int blockSize, int bufferSize) : base("DirectIOIndexInput(path=\"" + path + "\")")
        {
            this.channel = FileChannel.Open(path, StandardOpenOption.READ, GetDirectOpenOption());
            this.blockSize = blockSize;
            this.buffer = AllocateBuffer(bufferSize, blockSize);
            this.isOpen = true;
            this.isClosable = true;
            this.length = channel.Count();
            this.offset = 0L;
            this.filePos = -bufferSize;
            this.buffer.Limit(0);
        }

        // for clone/slice
        private DirectIOIndexInput(string description, DirectIOIndexInput other, long offset, long length) : base(description)
        {
            Objects.CheckFromIndexSize(offset, length, other.channel.Count);
            int bufferSize = other.buffer.Capacity();
            this.buffer = AllocateBuffer(bufferSize, other.blockSize);
            this.blockSize = other.blockSize;
            this.channel = other.channel;
            this.isOpen = true;
            this.isClosable = false;
            this.length = length;
            this.offset = offset;
            this.filePos = -bufferSize;
            buffer.Limit(0);
        }

        private static ByteBuffer AllocateBuffer(int bufferSize, int blockSize)
        {
            return ByteBuffer.AllocateDirect(bufferSize + blockSize - 1).AlignedSlice(blockSize).Order(LITTLE_ENDIAN);
        }

        public override void Dispose()
        {
            if (isOpen && isClosable)
            {
                channel.Dispose();
                isOpen = false;
            }
        }

        public override long GetFilePointer()
        {
            long filePointer = filePos + buffer.Position() - offset;
            // opening the input and immediately calling getFilePointer without calling readX (and thus
            // refill) first,
            // will result in negative value equal to bufferSize being returned,
            // due to the initialization method filePos = -bufferSize used in constructor.
            if (Asserts.Enabled && !(filePointer == -buffer.Capacity() - offset || filePointer >= 0))
                throw new InvalidOperationException("filePointer should either be initial value equal to negative buffer capacity, or larger than or equal to 0");
            return Math.Max(filePointer, 0);
        }

        public override void Seek(long pos)
        {
            if (pos != GetFilePointer())
            {
                long absolutePos = pos + offset;
                if (absolutePos >= filePos && absolutePos <= filePos + buffer.Limit())
                {
                    // the new position is within the existing buffer
                    buffer.Position(Math.ToIntExact(absolutePos - filePos));
                }
                else
                {
                    // do an actual seek/read
                    SeekInternal(pos);
                }
            }

            if (Asserts.Enabled && !(pos == GetFilePointer()))
                throw new InvalidOperationException("pos==GetFilePointer()");
        }

        private void SeekInternal(long pos)
        {
            long absPos = pos + offset;
            long alignedPos = absPos - (absPos % blockSize);
            filePos = alignedPos - buffer.Capacity();
            int delta = (int)((absPos - alignedPos));
            Refill(delta);
            buffer.Position(delta);
        }

        public override long Length()
        {
            return length;
        }

        public override byte ReadByte()
        {
            if (!buffer.HasRemaining)
            {
                Refill(1);
            }

            return buffer.Get();
        }

        public override short ReadShort()
        {
            if (buffer.Remaining() >= sizeof(short))
            {
                return buffer.GetShort();
            }
            else
            {
                return base.ReadShort();
            }
        }

        public override int ReadInt()
        {
            if (buffer.Remaining() >= sizeof(int))
            {
                return buffer.GetInt();
            }
            else
            {
                return base.ReadInt();
            }
        }

        public override long ReadLong()
        {
            if (buffer.Remaining() >= sizeof(long) )
            {
                return buffer.GetLong();
            }
            else
            {
                return base.ReadLong();
            }
        }

        private void Refill(int bytesToRead)
        {
            filePos += buffer.Capacity;
            // BaseDirectoryTestCase#testSeekPastEOF test for consecutive read past EOF,
            // hence throwing EOFException early to maintain buffer state (position in particular)
            if (filePos > offset + length || ((offset + length) - filePos < bytesToRead))
            {
                throw new System.IO.EndOfStreamException("read past EOF: " + this);
            }

            buffer.Clear();
            try
            {
                // read may return -1 here iff filePos == channel.size(), but that's ok as it just reaches
                // EOF
                // when filePos > channel.size(), an EOFException will be thrown from above
                channel.Read(buffer, filePos);
            }
            catch (System.IO.IOException ioe)
            {
                throw new System.IO.IOException(ioe.GetMessage() + ": " + this, ioe);
            }

            buffer.Flip();
        }

        public override void ReadBytes(byte[] dst, int offset, int len)
        {
            int toRead = len;
            while (true)
            {
                int left = buffer.Remaining;
                if (left < toRead)
                {
                    buffer.Get(dst, offset, left);
                    toRead -= left;
                    offset += left;
                    Refill(toRead);
                }
                else
                {
                    buffer.Get(dst, offset, toRead);
                    break;
                }
            }
        }

        public override void ReadInts(int[] dst, int offset, int len)
        {
            int remainingDst = len;
            while (remainingDst > 0)
            {
                int cnt = Math.Min(buffer.Remaining() / sizeof(int), remainingDst);
                buffer.AsIntBuffer().Get(dst, offset + len - remainingDst, cnt);
                buffer.Position(buffer.Position() + sizeof(int) * cnt);
                remainingDst -= cnt;
                if (remainingDst > 0)
                {
                    if (buffer.HasRemaining())
                    {
                        dst[offset + len - remainingDst] = ReadInt();
                        --remainingDst;
                    }
                    else
                    {
                        Refill(remainingDst * sizeof(int));
                    }
                }
            }
        }

        public override void ReadFloats(float[] dst, int offset, int len)
        {
            int remainingDst = len;
            while (remainingDst > 0)
            {
                int cnt = Math.Min(buffer.Remaining() / sizeof(float), remainingDst);
                buffer.AsFloatBuffer().Get(dst, offset + len - remainingDst, cnt);
                buffer.Position(buffer.Position() + sizeof(float) * cnt);
                remainingDst -= cnt;
                if (remainingDst > 0)
                {
                    if (buffer.HasRemaining())
                    {
                        dst[offset + len - remainingDst] = Float.IntBitsToFloat(ReadInt());
                        --remainingDst;
                    }
                    else
                    {
                        Refill(remainingDst * sizeof(float));
                    }
                }
            }
        }

        public override void ReadLongs(long[] dst, int offset, int len)
        {
            int remainingDst = len;
            while (remainingDst > 0)
            {
                int cnt = Math.Min(buffer.Remaining() / sizeof(long) , remainingDst);
                buffer.AsLongBuffer().Get(dst, offset + len - remainingDst, cnt);
                buffer.Position(buffer.Position() + sizeof(long)  * cnt);
                remainingDst -= cnt;
                if (remainingDst > 0)
                {
                    if (buffer.HasRemaining())
                    {
                        dst[offset + len - remainingDst] = ReadLong();
                        --remainingDst;
                    }
                    else
                    {
                        Refill(remainingDst * sizeof(long) );
                    }
                }
            }
        }

        public override DirectIOIndexInput Clone()
        {
            try
            {
                var clone = new DirectIOIndexInput("clone:" + this, this, offset, length);
                clone.SeekInternal(GetFilePointer());
                return clone;
            }
            catch (System.IO.IOException ioe)
            {
                throw new System.IO.IOException(nameof(IOException), ioe);
            }
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            if ((length | offset) < 0 || length > this.length - offset)
            {
                throw new ArgumentException("slice() " + sliceDescription + " out of bounds: " + this);
            }

            var slice = new DirectIOIndexInput(sliceDescription, this, this.offset + offset, length);
            slice.SeekInternal(0L);
            return slice;
        }
    }
}
