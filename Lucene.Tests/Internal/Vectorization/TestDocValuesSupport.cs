using System;
using J2N;
using Lucene.Util;
using Xunit;

namespace Lucene.Internal.Vectorization;

public class TestDocValuesSupport : BaseVectorizationTestCase
{
    private sealed class ArrayLongValues(long[] values) : LongValues
    {
        public override long Get(long index) => values[index];
    }

    [Fact]
    public virtual void TestRangeIntoBitSet()
    {
        DocValuesRangeSupport expectedSupport = LUCENE_PROVIDER.GetDocValuesRangeSupport();
        DocValuesRangeSupport actualSupport = PANAMA_OR_NATIVE_PROVIDER.GetDocValuesRangeSupport();

        int[] sizes = [0, 1, 2, 7, 8, 9, 15, 16, 17, 31, 32, 33, 63, 64, 65, 129, 1025];
        foreach (int size in sizes)
        {
            var data = new long[size + 13];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = Random().NextInt() switch
                {
                    int r when r % 17 == 0 => long.MinValue,
                    int r when r % 19 == 0 => long.MaxValue,
                    int r => r
                };
            }

            var values = new ArrayLongValues(data);
            int from = size == 0 ? 0 : Random().NextInt(10);
            int to = from + size;
            int offset = from == 0 ? 0 : Random().NextInt(from + 1);
            int bitSetSize = Math.Max(1, to - offset + 7);
            var expected = new FixedBitSet(bitSetSize);
            var actual = new FixedBitSet(bitSetSize);

            (long min, long max)[] ranges =
            [
                (long.MinValue, long.MaxValue),
                (long.MinValue, 0),
                (0, long.MaxValue),
                (100, -100),
                (-1_000_000_000, 1_000_000_000),
                (42, 42)
            ];
            foreach (var (min, max) in ranges)
            {
                expected.Clear();
                actual.Clear();
                expectedSupport.RangeIntoBitSet(values, from, to, min, max, expected, offset);
                actualSupport.RangeIntoBitSet(values, from, to, min, max, actual, offset);
                AssertEquals($"size={size} from={from} offset={offset} range=[{min},{max}]", expected, actual);
            }
        }
    }

    [Fact]
    public virtual void TestSortedNumericRangeIntoBitSet()
    {
        DocValuesRangeSupport expectedSupport = LUCENE_PROVIDER.GetDocValuesRangeSupport();
        DocValuesRangeSupport actualSupport = PANAMA_OR_NATIVE_PROVIDER.GetDocValuesRangeSupport();

        int[] cardinalities = [1, 2, 3, 4, 8];
        foreach (int card in cardinalities)
        {
            int docs = 137;
            var data = new long[docs * card];
            var tmp = new long[card];
            for (int d = 0; d < docs; d++)
            {
                for (int c = 0; c < card; c++)
                {
                    tmp[c] = Random().NextLong(-1000, 1000);
                }

                Array.Sort(tmp);
                tmp.CopyTo(data, d * card);
            }

            var values = new ArrayLongValues(data);
            var expected = new FixedBitSet(docs + 5);
            var actual = new FixedBitSet(docs + 5);
            expectedSupport.SortedNumericRangeIntoBitSet(values, 3, docs - 2, card, -200, 200, expected, 2);
            actualSupport.SortedNumericRangeIntoBitSet(values, 3, docs - 2, card, -200, 200, actual, 2);
            AssertEquals($"card={card}", expected, actual);
        }
    }

    [Fact]
    public virtual void TestDecodeByteAligned()
    {
        DocValuesBulkDecodeSupport expectedSupport = LUCENE_PROVIDER.GetDocValuesBulkDecodeSupport();
        DocValuesBulkDecodeSupport actualSupport = PANAMA_OR_NATIVE_PROVIDER.GetDocValuesBulkDecodeSupport();

        int[] widths = [8, 16, 24, 32, 40, 48, 56, 64];
        int[] sizes = [0, 1, 2, 3, 4, 5, 7, 8, 9, 15, 16, 17, 31, 32, 33, 63, 64, 65, 1025];
        foreach (int bpv in widths)
        {
            int bytesPerValue = bpv / 8;
            int pad = bpv == 24 ? 1 : (bpv is 40 or 48 or 56 ? 8 - bytesPerValue : 0);
            foreach (int count in sizes)
            {
                int bytesOffset = Random().NextInt(5);
                int valuesOffset = Random().NextInt(5);
                var raw = new byte[bytesOffset + count * bytesPerValue + pad];
                Random().NextBytes(raw);
                var expected = new long[valuesOffset + count + 3];
                var actual = new long[expected.Length];
                Array.Fill(expected, -123456789L);
                Array.Fill(actual, -123456789L);
                expectedSupport.DecodeByteAligned(raw, bytesOffset, bpv, expected, valuesOffset, count);
                actualSupport.DecodeByteAligned(raw, bytesOffset, bpv, actual, valuesOffset, count);
                AssertArrayEquals(expected, actual);
            }
        }

        ExpectThrows(typeof(ArgumentException), () => actualSupport.DecodeByteAligned(new byte[16], 0, 12, new long[4], 0, 1));
    }
}
