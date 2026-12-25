using System.Runtime.InteropServices;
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

        ulong range = unchecked((ulong)(maxValue - minValue));
        if (Vector256.IsHardwareAccelerated && values is DirectBlock.Reader reader)
        {
            fromDoc = RangeOfBlocksIntoBitSet(reader, fromDoc, toDoc, minValue, range, bitSet, offset);
        }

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

    /// <summary>
    /// Compares the numbers by the block, and returns where the blocks end that the file holds as a whole.
    /// </summary>
    private static int RangeOfBlocksIntoBitSet(DirectBlock.Reader reader, int doc, int toDoc, long minValue, ulong range, FixedBitSet bitSet, int offset)
    {
        Vector256<long> min = Vector256.Create(minValue);
        Vector256<ulong> ranges = Vector256.Create(range);
        while (doc < toDoc)
        {
            ReadOnlySpan<long> block = reader.Block(doc);
            if (block.IsEmpty)
            {
                break;
            }

            ref long first = ref MemoryMarshal.GetReference(block);
            ulong matches = 0;
            for (int i = 0; i < DirectBlock.Size; i += 4)
            {
                Vector256<ulong> distance = (Vector256.LoadUnsafe(ref first, (nuint)i) - min).AsUInt64();
                matches |= (ulong)Vector256.LessThanOrEqual(distance, ranges).ExtractMostSignificantBits() << i;
            }

            int skipped = doc & (DirectBlock.Size - 1);
            int count = Math.Min(DirectBlock.Size - skipped, toDoc - doc);
            matches = matches >>> skipped & ulong.MaxValue >>> (DirectBlock.Size - count);
            if (matches != 0)
            {
                bitSet.OrMask(doc - offset, (long)matches, count);
            }

            doc += count;
        }

        return doc;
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
