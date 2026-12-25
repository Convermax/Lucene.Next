using static Lucene.Util.Packed.PackedInts;

namespace Lucene.Util.Packed;

/// <summary>
/// Base implementation for <see cref="PagedMutable"/> and <see cref="PagedGrowableWriter"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class AbstractPagedMutable<T> : LongValues, IAccountable, IWithSubMutables, IAbstractPagedMutable
    where T : class, IWithSubMutables
{
    internal static readonly int MIN_BLOCK_SIZE = 1 << 6;
    internal static readonly int MAX_BLOCK_SIZE = 1 << 30;
    internal readonly long size;
    internal readonly int pageShift;
    internal readonly int pageMask;
    public PackedInts.Mutable[] subMutables { get; internal set; }

    internal readonly int bitsPerValue;
    internal AbstractPagedMutable(int bitsPerValue, long size, int pageSize)
    {
        this.bitsPerValue = bitsPerValue;
        this.size = size;
        pageShift = CheckBlockSize(pageSize, MIN_BLOCK_SIZE, MAX_BLOCK_SIZE);
        pageMask = pageSize - 1;
        int numPages = NumBlocks(size, pageSize);
        subMutables = new PackedInts.Mutable[numPages];
    }

    protected void FillPages()
    {
        int numPages = NumBlocks(size, PageSize());
        for (int i = 0; i < numPages; ++i)
        {
            // do not allocate for more entries than necessary on the last page
            int valueCount = i == numPages - 1 ? LastPageSize(size) : PageSize();
            subMutables[i] = NewMutable(valueCount, bitsPerValue);
        }
    }

    protected abstract PackedInts.Mutable NewMutable(int valueCount, int bitsPerValue);
    internal int LastPageSize(long size)
    {
        int sz = IndexInPage(size);
        return sz == 0 ? PageSize() : sz;
    }

    internal int PageSize()
    {
        return pageMask + 1;
    }

    /// <summary>
    /// The number of values.
    /// </summary>
    public long Size()
    {
        return size;
    }

    internal int PageIndex(long index)
    {
        return (int)(index >>> pageShift);
    }

    internal int IndexInPage(long index)
    {
        return (int)index & pageMask;
    }

    public override long Get(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < size))
            throw new InvalidOperationException("index=" + index + " size=" + size);
        int pageIndex = PageIndex(index);
        int indexInPage = IndexInPage(index);
        return subMutables[pageIndex][indexInPage];
    }

    /// <summary>
    /// Set value at <c>index</c>.
    /// </summary>
    public void Set(long index, long value)
    {
        if (Asserts.Enabled && !(index >= 0 && index < size))
            throw new InvalidOperationException("index>=0&&index<size");
        int pageIndex = PageIndex(index);
        int indexInPage = IndexInPage(index);
        subMutables[pageIndex][indexInPage] = value;
    }

    public virtual long BaseRamBytesUsed()
    {
        return RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF + sizeof(long) + 3 * sizeof(int);
    }

    public virtual long RamBytesUsed()
    {
        long bytesUsed = RamUsageEstimator.AlignObjectSize(BaseRamBytesUsed());
        bytesUsed += RamUsageEstimator.AlignObjectSize(RamUsageEstimator.ShallowSizeOf(subMutables));
        foreach (PackedInts.Mutable gw in subMutables)
        {
            bytesUsed += gw.RamBytesUsed();
        }

        return bytesUsed;
    }

    protected abstract T NewUnfilledCopy(long newSize);
    /// <summary>
    /// Create a new copy of size <c>newSize</c> based on the content of this buffer. This method
    /// is much more efficient than creating a new instance and copying values one by one.
    /// </summary>
    public T Resize(long newSize)
    {
        T copy = NewUnfilledCopy(newSize);
        int numCommonPages = Math.Min(copy.subMutables.Length, subMutables.Length);
        long[] copyBuffer = new long[1024];
        for (int i = 0; i < copy.subMutables.Length; ++i)
        {
            int valueCount = i == copy.subMutables.Length - 1 ? LastPageSize(newSize) : PageSize();
            int bpv = i < numCommonPages ? subMutables[i].GetBitsPerValue() : this.bitsPerValue;
            copy.subMutables[i] = NewMutable(valueCount, bpv);
            if (i < numCommonPages)
            {
                int copyLength = Math.Min(valueCount, subMutables[i].Size());
                PackedInts.Copy(subMutables[i], 0, copy.subMutables[i], 0, copyLength, copyBuffer);
            }
        }

        return copy;
    }

    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[], int)"/>.
    /// </summary>
    public T Grow(long minSize)
    {
        if (Asserts.Enabled && !(minSize >= 0))
            throw new InvalidOperationException("minSize>=0");
        if (minSize <= Size())
        {
            T result = (T)(object)this;
            return result;
        }

        long extra = minSize >>> 3;
        if (extra < 3)
        {
            extra = 3;
        }

        long newSize = minSize + extra;
        return Resize(newSize);
    }

    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[])"/>.
    /// </summary>
    public T Grow()
    {
        return Grow(Size() + 1);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(size=" + Size() + ",pageSize=" + PageSize() + ")";
    }

    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[])"/>.
    /// </summary>
    IAbstractPagedMutable IAbstractPagedMutable.Grow()
    {
        return (IAbstractPagedMutable)Grow();
    }

    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[], int)"/>.
    /// </summary>
    IAbstractPagedMutable IAbstractPagedMutable.Grow(long minSize)
    {
        return (IAbstractPagedMutable)Grow(minSize);
    }

    /// <summary>
    /// Create a new copy of size <c>newSize</c> based on the content of this buffer. This method
    /// is much more efficient than creating a new instance and copying values one by one.
    /// </summary>
    IAbstractPagedMutable IAbstractPagedMutable.Resize(long newSize)
    {
        return (IAbstractPagedMutable)Resize(newSize);
    }

    public new long this[long index]
    {
        get
        {
            return Get(index);
        }

        set
        {
            Set(index, value);
        }
    }
}

public interface IWithSubMutables
{
    PackedInts.Mutable[] subMutables { get; }
}

/// <summary>
/// Base implementation for <see cref="PagedMutable"/> and <see cref="PagedGrowableWriter"/>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IAbstractPagedMutable
{
    long this[long index] { get; set; }
    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[])"/>.
    /// </summary>
    IAbstractPagedMutable Grow();
    /// <summary>
    /// Similar to <see cref="Lucene.Util.ArrayUtil.Grow(long[], int)"/>.
    /// </summary>
    IAbstractPagedMutable Grow(long minSize);
    /// <summary>
    /// Create a new copy of size <c>newSize</c> based on the content of this buffer. This method
    /// is much more efficient than creating a new instance and copying values one by one.
    /// </summary>
    IAbstractPagedMutable Resize(long newSize);
    long BaseRamBytesUsed();
    long RamBytesUsed();
}
