using Lucene.Util;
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

namespace Lucene.Util.Packed;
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

    public long this[int index]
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