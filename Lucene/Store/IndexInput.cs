namespace Lucene.Store;

/// <summary>
/// <para>
/// Abstract base class for input from a file in a <see cref="Directory"/>. A random-access input stream.
/// Used for all Lucene index input operations.
/// </para>
/// <para>
/// <c>IndexInput</c> may only be used from one thread, because it is not thread safe (it keeps
/// internal state like file position). To allow multithreaded use, every <c>IndexInput</c> instance
/// must be cloned before it is used in another thread. Subclasses must therefore implement <c>Clone()</c>, returning a new <c>IndexInput</c> which operates on the same underlying resource, but
/// positioned independently.
/// </para>
/// <para>
/// <b>Warning:</b> Lucene never closes cloned <c>IndexInput</c>s, it will only call <c>Dispose()</c> on the original object.
/// </para>
/// <para>
/// If you access the cloned IndexInput after closing the original object, any <c>readXXX</c> methods will throw <see cref="ObjectDisposedException"/>.
/// </para>
/// <para>
/// If any read or seek goes beyond the end of the file, it will throw <see cref="EndOfStreamException"/>. If
/// any read or seek throws an <see cref="IOException"/> (including <see cref="EndOfStreamException"/>), then the stream
/// is in an undetermined state and it is recommended to close it.
/// </para>
/// <para>
/// <b>Warning:</b> Casting an <c>IndexInput</c> directly to <see cref="IRandomAccessInput"/> is not
/// supported, although implementations may implement that interface. The only supported way to
/// obtain <see cref="IRandomAccessInput"/> is by calling <c>RandomAccessSlice(long, long)</c>, which
/// always returns a <b>new</b> slice, independent from the original <c>IndexInput</c>. Casting the
/// original input may modify the state of the <c>IndexInput</c> when doing random accesses and
/// needs to be avoided.
/// </para>
/// </summary>
/// <seealso cref="Directory"/>
public abstract class IndexInput : DataInput, IDisposable
{
    private protected readonly ResourceDescription description;
    /// <summary>
    /// resourceDescription should be a non-null, opaque string describing this resource; it's returned
    /// from <see cref="ToString"/>.
    /// </summary>
    protected IndexInput(string resourceDescription)
    {
        if (resourceDescription == null)
        {
            throw new ArgumentException("resourceDescription must not be null");
        }

        description = new ResourceDescription(resourceDescription, null);
    }

    private protected IndexInput(ResourceDescription description)
    {
        this.description = description;
    }

    /// <summary>
    /// What an input is. Java puts the text together for every slice, and a search makes several. Here that waits until somebody asks.
    /// </summary>
    internal sealed class ResourceDescription(string name, ResourceDescription sliceOf)
    {
        public override string ToString() => sliceOf == null ? name : sliceOf + " [slice=" + name + "]";
    }

    /// <summary>
    /// Closes the stream to further operations.
    /// </summary>
    public abstract void Dispose();
    /// <summary>
    /// Returns the current position in this file, where the next read will occur.
    /// </summary>
    /// <seealso cref="Seek(long)"/>
    public abstract long FilePointer { get; }
    /// <summary>
    /// Sets current position in this file, where the next read will occur. If this is beyond the end
    /// of the file then this will throw <see cref="EndOfStreamException"/>. If this method throws any <see cref="IOException"/> (including <see cref="EndOfStreamException"/>), then the stream is in an undetermined state and
    /// it is recommended to close it.
    /// </summary>
    /// <seealso cref="FilePointer"/>
    public abstract void Seek(long pos);
    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// Behavior is functionally equivalent to seeking to <c>FilePointer + numBytes</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="FilePointer"/>
    /// <seealso cref="Seek(long)"/>
    public override void SkipBytes(long numBytes)
    {
        if (numBytes < 0)
        {
            throw new ArgumentException("numBytes must be >= 0, got " + numBytes);
        }

        long skipTo = FilePointer + numBytes;
        Seek(skipTo);
    }

    /// <summary>
    /// The number of bytes in the file.
    /// </summary>
    public abstract long Length { get; }
    public override string ToString()
    {
        return description.ToString();
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// <b>Warning:</b> Lucene never closes cloned <c>IndexInput</c>s, it will only call <see cref="Dispose()"/> on the original object.
    /// </para>
    /// <para>
    /// If you access the cloned IndexInput after closing the original object, any <c>readXXX</c> methods will throw <see cref="ObjectDisposedException"/>.
    /// </para>
    /// <para>
    /// This method is NOT thread safe, so if the current <c>IndexInput</c> is being used by one
    /// thread while <c>clone</c> is called by another, disaster could strike.
    /// </para>
    /// </summary>
    public override IndexInput Clone()
    {
        return (IndexInput)base.Clone();
    }

    /// <summary>
    /// Creates a slice of this index input, with the given description, offset, and length. The slice
    /// is sought to the beginning.
    /// </summary>
    public abstract IndexInput Slice(string sliceDescription, long offset, long length);
    /// <summary>
    /// <para>
    /// Create a slice with a new <see cref="IOContext"/>. This is typically used by <see cref="Lucene.Codecs.CompoundFormat"/>
    /// implementations to modify the <see cref="IOContext"/> for specific files within the compound file.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: only certain <see cref="IOContext"/> may be usable here, depending on how this
    /// instance was opened.
    /// </para>
    /// <para>
    /// The default implementation delegates to <see cref="Slice(string, long, long)"/> and ignores the
    /// <see cref="IOContext"/>.
    /// </para>
    /// </summary>
    public virtual IndexInput Slice(string sliceDescription, long offset, long length, IOContext context)
    {
        return Slice(sliceDescription, offset, length);
    }

    /// <summary>
    /// Subclasses call this to get the String for resourceDescription of a slice of this <c>IndexInput</c>.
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
    /// <para>
    /// Creates a new random-access slice of this index input, independent from the original input with
    /// the given offset and length. This is the only supported way to obtain a <see cref="IRandomAccessInput"/> from an <c>IndexInput</c>; casting an <c>IndexInput</c> directly to <see cref="IRandomAccessInput"/> is not supported.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="Slice(string, long, long)"/>, and if it doesn't support random access, it
    /// implements absolute reads as seek+read.
    /// </para>
    /// </summary>
    public virtual IRandomAccessInput GetRandomAccessSlice(long offset, long length)
    {
        IndexInput slice = Slice("randomaccess", offset, length);
        if (slice is IRandomAccessInput rai)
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

    private sealed class AnonymousRandomAccessInput : IRandomAccessInput
    {
        public long Length
        {
            get
            {
                if (Asserts.Enabled && !(length == slice.Length))
                    throw new InvalidOperationException("length==slice.Length()");
                return slice.Length;
            }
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
    /// <para>
    /// Optional method: Give a hint to this input that some bytes will be read in the near future.
    /// IndexInput implementations may take advantage of this hint to start fetching pages of data
    /// immediately from storage.
    /// </para>
    /// <para>
    /// The default implementation is a no-op.
    /// </para>
    /// </summary>
    /// <param name="offset">start offset</param>
    /// <param name="length">the number of bytes to prefetch</param>
    /// <returns>true if prefetch actually prefetched something, hence user can benefit from deferring
    ///     reading the prefetched memory block.</returns>
    public virtual bool Prefetch(long offset, long length)
    {
        return false;
    }

    /// <summary>
    /// <para>
    /// Optional method: Updates the <c>IOContext</c> to specify a new read access pattern. IndexInput
    /// implementations may take advantage of this hint to optimize reads from storage.
    /// </para>
    /// <para>
    /// The default implementation is a no-op.
    /// </para>
    /// </summary>
    public virtual void UpdateIOContext(IOContext context)
    {
    }

    /// <summary>
    /// <para>
    /// Returns false if callers reading with the given <c>IOContext</c> should open the file again
    /// rather than read through this input. This is a hint based on the advice applied when this input
    /// was opened or sliced.
    /// </para>
    /// <para>
    /// The default implementation returns <c>true</c>, so callers never open the file again.
    /// </para>
    /// </summary>
    public virtual bool IsEfficientFor(IOContext context)
    {
        return true;
    }

    /// <summary>
    /// <para>
    /// Returns a hint whether all the contents of this input are resident in physical memory. It's a
    /// hint because the operating system may have paged out some of the data by the time this method
    /// returns. If the value is <c>true</c>, then it's likely that the contents of this input are resident
    /// in physical memory. A value of <c>false</c> does not imply that the contents are not resident in
    /// physical memory. <c>null</c> is returned if it is not possible to determine.
    /// </para>
    /// <para>
    /// This runs in linear time with the <see cref="Length"/> of this input / page size.
    /// </para>
    /// <para>
    /// The default implementation returns <c>null</c>.
    /// </para>
    /// </summary>
    public virtual bool? IsLoaded => null;
}
