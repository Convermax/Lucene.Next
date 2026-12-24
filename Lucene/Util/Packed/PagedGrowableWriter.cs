namespace Lucene.Util.Packed;

public sealed class PagedGrowableWriter : AbstractPagedMutable<PagedGrowableWriter>
{
    internal readonly float acceptableOverheadRatio;
    /// <summary>
    /// Create a new {@link PagedGrowableWriter} instance.
    /// </summary>
    /// <param name = "size">the number of values to store.</param>
    /// <param name = "pageSize">the number of values per page</param>
    /// <param name = "startBitsPerValue">the initial number of bits per value</param>
    /// <param name = "acceptableOverheadRatio">an acceptable overhead ratio</param>
    public PagedGrowableWriter(long size, int pageSize, int startBitsPerValue, float acceptableOverheadRatio) : this(size, pageSize, startBitsPerValue, acceptableOverheadRatio, true)
    {
    }

    internal PagedGrowableWriter(long size, int pageSize, int startBitsPerValue, float acceptableOverheadRatio, bool fillPages) : base(startBitsPerValue, size, pageSize)
    {
        this.acceptableOverheadRatio = acceptableOverheadRatio;
        if (fillPages)
        {
            FillPages();
        }
    }

    protected override Lucene.Util.Packed.PackedInts.Mutable NewMutable(int valueCount, int bitsPerValue)
    {
        return new GrowableWriter(bitsPerValue, valueCount, acceptableOverheadRatio);
    }

    protected override PagedGrowableWriter NewUnfilledCopy(long newSize)
    {
        return new PagedGrowableWriter(newSize, PageSize(), bitsPerValue, acceptableOverheadRatio, false);
    }

    public override long BaseRamBytesUsed()
    {
        return base.BaseRamBytesUsed() + sizeof(float);
    }
}
