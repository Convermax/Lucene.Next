using J2N;
using static Lucene.Util.Packed.MonotonicBlockPackedReader;

namespace Lucene.Util.Packed;

internal class MonotonicLongValues : DeltaPackedLongValues
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(MonotonicLongValues));
    internal readonly float[] averages;
    internal MonotonicLongValues(int pageShift, int pageMask, PackedInts.Reader[] values, long[] mins, float[] averages, long size, long ramBytesUsed) : base(pageShift, pageMask, values, mins, size, ramBytesUsed)
    {
        if (Asserts.Enabled && !(values.Length == averages.Length))
            throw new InvalidOperationException("values.length==averages.length");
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
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Builder));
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
