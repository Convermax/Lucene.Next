using Org.Apache.Lucene.Codecs;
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
public abstract class IndexInput : Org.Apache.Lucene.Store.DataInput, IDisposable
{
    private readonly string resourceDescription;
    /// <summary>
    /// resourceDescription should be a non-null, opaque string describing this resource; it's returned
    /// from {@link #toString}.
    /// </summary>
    protected IndexInput(string resourceDescription)
    {
        if (resourceDescription == null)
        {
            throw new ArgumentException("resourceDescription must not be null");
        }

        this.resourceDescription = resourceDescription;
    }

    /// <summary>
    /// Closes the stream to further operations.
    /// </summary>
    public abstract virtual void Dispose();
    /// <summary>
    /// Returns the current position in this file, where the next read will occur.
    /// </summary>
    /// <remarks>@see#seek(long)</remarks>
    public abstract long GetFilePointer();
    /// <summary>
    /// Sets current position in this file, where the next read will occur. If this is beyond the end
    /// of the file then this will throw {@code EOFException} and then the stream is in an undetermined
    /// state.
    /// </summary>
    /// <remarks>@see#getFilePointer()</remarks>
    public abstract void Seek(long pos);
    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>Behavior is functionally equivalent to seeking to <code>getFilePointer() + numBytes</code>.
    /// </summary>
    /// <remarks>
    /// @see#getFilePointer()
    /// @see#seek(long)
    /// </remarks>
    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        long skipTo = GetFilePointer() + numBytes;
        Seek(skipTo);
    }

    /// <summary>
    /// The number of bytes in the file.
    /// </summary>
    public abstract long Length();
    public override string ToString()
    {
        return resourceDescription;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p><b>Warning:</b> Lucene never closes cloned {@code IndexInput}s, it will only call {@link
    /// #close()} on the original object.
    /// 
    /// <p>If you access the cloned IndexInput after closing the original object, any <code>readXXX
    /// </code> methods will throw {@link AlreadyClosedException}.
    /// 
    /// <p>This method is NOT thread safe, so if the current {@code IndexInput} is being used by one
    /// thread while {@code clone} is called by another, disaster could strike.
    /// </summary>
    public override IndexInput Clone()
    {
        return (IndexInput)(base.Clone());
    }

    /// <summary>
    /// Creates a slice of this index input, with the given description, offset, and length. The slice
    /// is sought to the beginning.
    /// </summary>
    public abstract IndexInput Slice(string sliceDescription, long offset, long length);
    /// <summary>
    /// Create a slice with a specific {@link ReadAdvice}. This is typically used by {@link
    /// CompoundFormat} implementations to honor the {@link ReadAdvice} of each file within the
    /// compound file.
    /// 
    /// <p>The default implementation delegates to {@link #slice(String, long, long)} and ignores the
    /// {@link ReadAdvice}.
    /// </summary>
    public virtual IndexInput Slice(string sliceDescription, long offset, long length, ReadAdvice readAdvice)
    {
        return Slice(sliceDescription, offset, length);
    }

    /// <summary>
    /// Subclasses call this to get the String for resourceDescription of a slice of this {@code
    /// IndexInput}.
    /// </summary>
    protected virtual string GetFullSliceDescription(string sliceDescription)
    {
        if (sliceDescription == null)
        {
            // Clones pass null sliceDescription:
            return ToString();
        }
        else
        {
            return ToString() + " [slice=" + sliceDescription + "]";
        }
    }

    /// <summary>
    /// Creates a random-access slice of this index input, with the given offset and length.
    /// 
    /// <p>The default implementation calls {@link #slice}, and it doesn't support random access, it
    /// implements absolute reads as seek+read.
    /// </summary>
    public virtual RandomAccessInput RandomAccessSlice(long offset, long length)
    {
        IndexInput slice = Slice("randomaccess", offset, length);
        if (slice is RandomAccessInput)
        {
            // slice() already supports random access
            return (RandomAccessInput)(slice);
        }
        else
        {
            // return default impl
            return new AnonymousRandomAccessInput(length, slice);
        }
    }

    private sealed class AnonymousRandomAccessInput : RandomAccessInput
    {
        public long Length()
        {
            if (!(length == slice.Length()))
                Debug.Fail("length==slice.Length()");
            return slice.Length();
        }

        public byte ReadByte(long pos)
        {
            slice.Seek(pos);
            return slice.ReadByte();
        }

        public void ReadBytes(long pos, byte[] bytes, int offset, int length)
        {
            slice.Seek(pos);
            slice.ReadBytes(bytes, offset, length);
        }

        public short ReadShort(long pos)
        {
            slice.Seek(pos);
            return slice.ReadShort();
        }

        public int ReadInt(long pos)
        {
            slice.Seek(pos);
            return slice.ReadInt();
        }

        public long ReadLong(long pos)
        {
            slice.Seek(pos);
            return slice.ReadLong();
        }

        public void Prefetch(long offset, long length)
        {
            slice.Prefetch(offset, length);
        }

        public override string ToString()
        {
            return "RandomAccessInput(" + this.ToString() + ")";
        }

        private readonly long length;
        private readonly IndexInput slice;
        public AnonymousRandomAccessInput(long length, IndexInput slice)
        {
            this.length = length;
            this.slice = slice;
        }
    }

    /// <summary>
    /// Optional method: Give a hint to this input that some bytes will be read in the near future.
    /// IndexInput implementations may take advantage of this hint to start fetching pages of data
    /// immediately from storage.
    /// 
    /// <p>The default implementation is a no-op.
    /// </summary>
    /// <param name = "offset">start offset</param>
    /// <param name = "length">the number of bytes to prefetch</param>
    public virtual void Prefetch(long offset, long length)
    {
    }
}