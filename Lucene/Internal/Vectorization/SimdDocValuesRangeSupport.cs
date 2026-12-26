using System.Runtime.Intrinsics;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Internal.Vectorization;

internal sealed class SimdDocValuesRangeSupport : IDocValuesRangeSupport
{
    internal static readonly SimdDocValuesRangeSupport Instance = new SimdDocValuesRangeSupport();

    private SimdDocValuesRangeSupport()
    {
    }

    public void RangeIntoBitSet(LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        if (minValue > maxValue)
        {
            return;
        }

        if (values is DirectBlock.Reader reader)
        {
            reader.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
            return;
        }

        ulong range = unchecked((ulong)(maxValue - minValue));
        if (toDoc - fromDoc < 16)
        {
            for (int k = fromDoc; k < toDoc; k++)
            {
                if (unchecked((ulong)(values.Get(k) - minValue)) <= range)
                {
                    bitSet.Set(k - offset);
                }
            }

            return;
        }

        RangeIntoBitSetSimd(values, fromDoc, toDoc, minValue, range, bitSet, offset);
    }

    private static void RangeIntoBitSetSimd(LongValues values, int fromDoc, int toDoc, long minValue, ulong range, FixedBitSet bitSet, int offset)
    {
        int d = fromDoc;
        if (Vector256.IsHardwareAccelerated && toDoc - d >= 8)
        {
            var minVec = Vector256.Create(minValue);
            var rangeVec = Vector256.Create(range);
            int loopEnd = toDoc - ((toDoc - d) & 7);
            for (; d < loopEnd; d += 8)
            {
                var v0 = Vector256.Create(values.Get(d), values.Get(d + 1), values.Get(d + 2), values.Get(d + 3));
                var v1 = Vector256.Create(values.Get(d + 4), values.Get(d + 5), values.Get(d + 6), values.Get(d + 7));
                ulong m0 = Vector256.LessThanOrEqual((v0 - minVec).AsUInt64(), rangeVec).ExtractMostSignificantBits();
                ulong m1 = Vector256.LessThanOrEqual((v1 - minVec).AsUInt64(), rangeVec).ExtractMostSignificantBits();
                ulong mask = m0 | (m1 << 4);
                if (mask != 0)
                {
                    bitSet.OrMask(d - offset, (long)mask, 8);
                }
            }
        }
        else if (Vector128.IsHardwareAccelerated && toDoc - d >= 2)
        {
            var minVec = Vector128.Create(minValue);
            var rangeVec = Vector128.Create(range);
            int loopEnd = toDoc - ((toDoc - d) & 1);
            for (; d < loopEnd; d += 2)
            {
                var v = Vector128.Create(values.Get(d), values.Get(d + 1));
                ulong mask = Vector128.LessThanOrEqual((v - minVec).AsUInt64(), rangeVec).ExtractMostSignificantBits();
                if (mask != 0)
                {
                    bitSet.OrMask(d - offset, (long)mask, 2);
                }
            }
        }

        for (; d < toDoc; d++)
        {
            if (unchecked((ulong)(values.Get(d) - minValue)) <= range)
            {
                bitSet.Set(d - offset);
            }
        }
    }
}
