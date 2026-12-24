namespace Lucene.Util.Packed;

/// <summary>
/// A <see cref="PagedMutable"/>. This class slices data into fixed-size blocks which have the same number
/// of bits per value. It can be a useful replacement for <see cref="Lucene.Util.Packed.PackedInts.Mutable"/> to store more
/// than 2B values.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class PagedMutable : AbstractPagedMutable<PagedMutable>
{
    internal readonly PackedInts.Format format;
    /// <summary>
    /// Create a new <see cref="Lucene.Util.Packed.PagedMutable"/> instance.
    /// </summary>
    /// <param name="size">the number of values to store.</param>
    /// <param name="pageSize">the number of values per page</param>
    /// <param name="bitsPerValue">the number of bits per value</param>
    /// <param name="acceptableOverheadRatio">an acceptable overhead ratio</param>
    public PagedMutable(long size, int pageSize, int bitsPerValue, float acceptableOverheadRatio) : this(size, pageSize, PackedInts.FastestFormatAndBits(pageSize, bitsPerValue, acceptableOverheadRatio))
    {
        FillPages();
    }

    internal PagedMutable(long size, int pageSize, PackedInts.FormatAndBits formatAndBits) : this(size, pageSize, formatAndBits.bitsPerValue, formatAndBits.format)
    {
    }

    internal PagedMutable(long size, int pageSize, int bitsPerValue, PackedInts.Format format) : base(bitsPerValue, size, pageSize)
    {
        this.format = format;
    }

    protected override PackedInts.Mutable NewMutable(int valueCount, int bitsPerValue)
    {
        if (Asserts.Enabled && !(this.bitsPerValue >= bitsPerValue))
            throw new InvalidOperationException("this.bitsPerValue>=bitsPerValue");
        return PackedInts.GetMutable(valueCount, this.bitsPerValue, format);
    }

    protected override PagedMutable NewUnfilledCopy(long newSize)
    {
        return new PagedMutable(newSize, PageSize(), bitsPerValue, format);
    }

    public override long BaseRamBytesUsed()
    {
        return base.BaseRamBytesUsed() + RamUsageEstimator.NUM_BYTES_OBJECT_REF;
    }
}
