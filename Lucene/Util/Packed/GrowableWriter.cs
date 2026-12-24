namespace Lucene.Util.Packed;

/// <summary>
/// <para>
/// Implements <see cref="Lucene.Util.Packed.PackedInts.Mutable"/>, but grows the bit count of the underlying packed ints
/// on-demand.
/// </para>
/// <para>
/// Beware that this class will accept to set negative values but in order to do this, it will
/// grow the number of bits per value to 64.
/// </para>
/// <para>
/// This API is for internal purposes only and might change in incompatible ways in the next release.
/// </para>
/// </summary>
public class GrowableWriter : PackedInts.Mutable
{
    private long currentMask;
    private PackedInts.Mutable current;
    private readonly float acceptableOverheadRatio;
    /// <summary>
    /// </summary>
    /// <param name = "startBitsPerValue">the initial number of bits per value, may grow depending on the data</param>
    /// <param name = "valueCount">the number of values</param>
    /// <param name = "acceptableOverheadRatio">an acceptable overhead ratio</param>
    public GrowableWriter(int startBitsPerValue, int valueCount, float acceptableOverheadRatio)
    {
        this.acceptableOverheadRatio = acceptableOverheadRatio;
        current = PackedInts.GetMutable(valueCount, startBitsPerValue, this.acceptableOverheadRatio);
        currentMask = Mask(current.GetBitsPerValue());
    }

    private static long Mask(int bitsPerValue)
    {
        return bitsPerValue == 64 ? ~0L : PackedInts.MaxValue(bitsPerValue);
    }

    public override long Get(int index)
    {
        return current[index];
    }

    public override int Size()
    {
        return current.Size();
    }

    public override int GetBitsPerValue()
    {
        return current.GetBitsPerValue();
    }

    public virtual PackedInts.Mutable GetMutable()
    {
        return current;
    }

    private void EnsureCapacity(long value)
    {
        if ((value & currentMask) == value)
        {
            return;
        }

        int bitsRequired = PackedInts.UnsignedBitsRequired(value);
        if (Asserts.Enabled && !(bitsRequired > current.GetBitsPerValue()))
            throw new InvalidOperationException("bitsRequired>current.GetBitsPerValue()");
        int valueCount = Size();
        PackedInts.Mutable next = PackedInts.GetMutable(valueCount, bitsRequired, acceptableOverheadRatio);
        PackedInts.Copy(current, 0, next, 0, valueCount, PackedInts.DEFAULT_BUFFER_SIZE);
        current = next;
        currentMask = Mask(current.GetBitsPerValue());
    }

    public override void Set(int index, long value)
    {
        EnsureCapacity(value);
        current[index] = value;
    }

    public override void Clear()
    {
        current.Clear();
    }

    public virtual GrowableWriter Resize(int newSize)
    {
        GrowableWriter next = new GrowableWriter(GetBitsPerValue(), newSize, acceptableOverheadRatio);
        int limit = Math.Min(Size(), newSize);
        PackedInts.Copy(current, 0, next, 0, limit, PackedInts.DEFAULT_BUFFER_SIZE);
        return next;
    }

    public override int Get(int index, long[] arr, int off, int len)
    {
        return current.Get(index, arr, off, len);
    }

    public override int Set(int index, long[] arr, int off, int len)
    {
        long max = 0;
        for (int i = off, end = off + len; i < end; ++i)
        {
            // bitwise or is nice because either all values are positive and the
            // or-ed result will require as many bits per value as the max of the
            // values, or one of them is negative and the result will be negative,
            // forcing GrowableWriter to use 64 bits per value
            max |= arr[i];
        }

        EnsureCapacity(max);
        return current.Set(index, arr, off, len);
    }

    public override void Fill(int fromIndex, int toIndex, long val)
    {
        EnsureCapacity(val);
        current.Fill(fromIndex, toIndex, val);
    }

    public override long RamBytesUsed()
    {
        return RamUsageEstimator.AlignObjectSize(RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF + sizeof(long) + sizeof(float)) + current.RamBytesUsed();
    }

    public new long this[int index]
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
