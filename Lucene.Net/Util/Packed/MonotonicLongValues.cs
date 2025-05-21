using static Org.Apache.Lucene.Util.Packed.MonotonicBlockPackedReader;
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
internal class MonotonicLongValues : DeltaPackedLongValues
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(MonotonicLongValues));
    internal readonly float[] averages;
    internal MonotonicLongValues(int pageShift, int pageMask, System.IO.TextReader[] values, long[] mins, float[] averages, long size, long ramBytesUsed) : base(pageShift, pageMask, values, mins, size, ramBytesUsed)
    {
        if (!(values.Length == averages.Length))
            Debug.Fail("values.length==averages.length");
        this.averages = averages;
    }

    internal override long Get(int block, int element)
    {
        return Expected(mins[block], averages[block], element) + values[block][element];
    }

    internal override int DecodeBlock(int block, long[] dest)
    {
        int count = base.DecodeBlock(block, dest);
        float average = averages[block];
        for (int i = 0; i < count; ++i)
        {
            dest[i] += Expected(0, average, i);
        }

        return count;
    }

    internal class Builder : DeltaPackedLongValues.Builder
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Org.Apache.Lucene.Search.BooleanQuery.Builder));
        internal float[] averages;
        internal Builder(int pageSize, float acceptableOverheadRatio) : base(pageSize, acceptableOverheadRatio)
        {
            averages = new float[values.Length];
            ramBytesUsed += RamUsageEstimator.SizeOf(averages);
        }

        internal override long BaseRamBytesUsed()
        {
            return BASE_RAM_BYTES_USED;
        }

        public override MonotonicLongValues Build()
        {
            Finish();
            pending = null;
            PackedInts.Reader[] values = ArrayUtil.CopyOfSubArray(this.values, 0, valuesOff);
            long[] mins = ArrayUtil.CopyOfSubArray(this.mins, 0, valuesOff);
            float[] averages = ArrayUtil.CopyOfSubArray(this.averages, 0, valuesOff);
            long ramBytesUsed = MonotonicLongValues.BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(values) + RamUsageEstimator.SizeOf(mins) + RamUsageEstimator.SizeOf(averages);
            return new MonotonicLongValues(pageShift, pageMask, values, mins, averages, size, ramBytesUsed);
        }

        internal override void Pack(long[] values, int numValues, int block, float acceptableOverheadRatio)
        {
            float average = numValues == 1 ? 0 : (float)((values[numValues - 1] - values[0])) / (numValues - 1);
            for (int i = 0; i < numValues; ++i)
            {
                values[i] -= Expected(0, average, i);
            }

            base.Pack(values, numValues, block, acceptableOverheadRatio);
            averages[block] = average;
        }

        internal override void Grow(int newBlockCount)
        {
            base.Grow(newBlockCount);
            ramBytesUsed -= RamUsageEstimator.SizeOf(averages);
            averages = ArrayUtil.GrowExact(averages, newBlockCount);
            ramBytesUsed += RamUsageEstimator.SizeOf(averages);
        }
    }
}