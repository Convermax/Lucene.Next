using Org.Apache.Lucene.Util;
using static Org.Apache.Lucene.Util.Packed.PackedInts;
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

namespace Org.Apache.Lucene.Util.Packed;
internal class DeltaPackedLongValues : PackedLongValues
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(DeltaPackedLongValues));
    internal readonly long[] mins;
    internal DeltaPackedLongValues(int pageShift, int pageMask, System.IO.TextReader[] values, long[] mins, long size, long ramBytesUsed) : base(pageShift, pageMask, values, size, ramBytesUsed)
    {
        if (!(values.Length == mins.Length))
            Debug.Fail("values.length==mins.length");
        this.mins = mins;
    }

    internal override long Get(int block, int element)
    {
        return mins[block] + values[block][element];
    }

    internal override int DecodeBlock(int block, long[] dest)
    {
        int count = base.DecodeBlock(block, dest);
        long min = mins[block];
        for (int i = 0; i < count; ++i)
        {
            dest[i] += min;
        }

        return count;
    }

    internal class Builder : PackedLongValues.Builder
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Org.Apache.Lucene.Search.BooleanQuery.Builder));
        internal long[] mins;
        internal Builder(int pageSize, float acceptableOverheadRatio) : base(pageSize, acceptableOverheadRatio)
        {
            mins = new long[values.Length];
            ramBytesUsed += RamUsageEstimator.SizeOf(mins);
        }

        internal override long BaseRamBytesUsed()
        {
            return BASE_RAM_BYTES_USED;
        }

        public override DeltaPackedLongValues Build()
        {
            Finish();
            pending = null;
            PackedInts.Reader[] values = ArrayUtil.CopyOfSubArray(this.values, 0, valuesOff);
            long[] mins = ArrayUtil.CopyOfSubArray(this.mins, 0, valuesOff);
            long ramBytesUsed = DeltaPackedLongValues.BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(values) + RamUsageEstimator.SizeOf(mins);
            return new DeltaPackedLongValues(pageShift, pageMask, values, mins, size, ramBytesUsed);
        }

        internal override void Pack(long[] values, int numValues, int block, float acceptableOverheadRatio)
        {
            long min = values[0];
            for (int i = 1; i < numValues; ++i)
            {
                min = Math.Min(min, values[i]);
            }

            for (int i = 0; i < numValues; ++i)
            {
                values[i] -= min;
            }

            base.Pack(values, numValues, block, acceptableOverheadRatio);
            mins[block] = min;
        }

        internal override void Grow(int newBlockCount)
        {
            base.Grow(newBlockCount);
            ramBytesUsed -= RamUsageEstimator.SizeOf(mins);
            mins = ArrayUtil.GrowExact(mins, newBlockCount);
            ramBytesUsed += RamUsageEstimator.SizeOf(mins);
        }
    }
}