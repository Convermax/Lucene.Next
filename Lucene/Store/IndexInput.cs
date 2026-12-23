using Lucene.Codecs;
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

namespace Lucene.Store;
public abstract class IndexInput : Lucene.Store.DataInput, IDisposable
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
    public abstract void Dispose();
    /// <summary>
    /// Returns the current position in this file, where the next read will occur.
    /// </summary>
    /// <remarks>@see#seek(long)</remarks>
    public abstract long GetFilePointer();
    /// <summary>
    /// Sets current position in this file, where the next read will occur. If this is beyond the end
    /// of the file then this will throw {@link EOFException}. If this method throws any {@link
    /// IOException} (including {@link EOFException}), then the stream is in an undetermined state and
    /// it is recommended to close it.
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
    /// Create a slice with a new {@link IOContext}. This is typically used by {@link CompoundFormat}
    /// implementations to modify the {@link IOContext} for specific files within the compound file.
    /// 
    /// <p><b>NOTE</b>: only certain {@link IOContext} may be usable here, depending on how this
    /// instance was opened.
    /// 
    /// <p>The default implementation delegates to {@link #slice(String, long, long)} and ignores the
    /// {@link IOContext}.
    /// </summary>
    public virtual IndexInput Slice(string sliceDescription, long offset, long length, Lucene.Store.IOContext context)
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
    /// Creates a new random-access slice of this index input, independent from the original input with
    /// the given offset and length. This is the only supported way to obtain a {@link
    /// RandomAccessInput} from an {@code IndexInput}; casting an {@code IndexInput} directly to {@link
    /// RandomAccessInput} is not supported.
    /// 
    /// <p>The default implementation calls {@link #slice}, and if it doesn't support random access, it
    /// implements absolute reads as seek+read.
    /// </summary>
    public virtual RandomAccessInput RandomAccessSlice(long offset, long length)
    {
        IndexInput slice = Slice("randomaccess", offset, length);
        if (slice is RandomAccessInput rai)
        {
            // slice() already supports random access
            return rai;
        }
        else
        {
            // return default impl
            return new AnonymousRandomAccessInput(length, slice, this);
        }
    }

    private sealed class AnonymousRandomAccessInput : RandomAccessInput
    {
        public long Length()
        {
            if (Asserts.Enabled && !(length == slice.Length()))
                throw new InvalidOperationException("length==slice.Length()");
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

        public bool Prefetch(long offset, long length)
        {
            return slice.Prefetch(offset, length);
        }

        public override string ToString()
        {
            return "RandomAccessInput(" + this.pclass.ToString() + ")";
        }

        private readonly long length;
        private readonly IndexInput slice;
        public AnonymousRandomAccessInput(long length, IndexInput slice, IndexInput pclass)
        {
            this.pclass = pclass;
            this.length = length;
            this.slice = slice;
        }
        private readonly IndexInput pclass;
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
    /// <returns>true if prefetch actually prefetched something, hence user can benefit from deferring
    ///     reading the prefetched memory block.</returns>
    public virtual bool Prefetch(long offset, long length)
    {
        return false;
    }

    /// <summary>
    /// Optional method: Updates the {@code IOContext} to specify a new read access pattern. IndexInput
    /// implementations may take advantage of this hint to optimize reads from storage.
    /// 
    /// <p>The default implementation is a no-op.
    /// </summary>
    public virtual void UpdateIOContext(Lucene.Store.IOContext context)
    {
    }

    /// <summary>
    /// Returns false if callers reading with the given {@code IOContext} should open the file again
    /// rather than read through this input. This is a hint based on the advice applied when this input
    /// was opened or sliced.
    ///
    /// <p>The default implementation returns {@code true}, so callers never open the file again.
    /// </summary>
    public virtual bool IsEfficientFor(Lucene.Store.IOContext context)
    {
        return true;
    }

    /// <summary>
    /// Returns a hint whether all the contents of this input are resident in physical memory. It's a
    /// hint because the operating system may have paged out some of the data by the time this method
    /// returns. If the optional is true, then it's likely that the contents of this input are resident
    /// in physical memory. A value of false does not imply that the contents are not resident in
    /// physical memory. An empty optional is returned if it is not possible to determine.
    /// 
    /// <p>This runs in linear time with the {@link #length()} of this input / page size.
    /// 
    /// <p>The default implementation returns an empty optional.
    /// </summary>
    public virtual Optional<bool> IsLoaded()
    {
        return Optional<bool>.Empty();
    }
}