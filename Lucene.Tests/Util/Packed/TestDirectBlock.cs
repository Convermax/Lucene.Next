using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Util.Packed;

/// <summary>
/// Our own, Java has no such class: whatever is asked for, and in whatever order, a reader of blocks gives what the plain one gives.
/// </summary>
public class TestDirectBlock : LuceneTestCase
{
    public virtual void TestAllWidthsInAnyOrder()
    {
        using Directory dir = NewDirectory();
        foreach (int bitsPerValue in DirectWriter.SupportedBitsPerValue)
        {
            // also a file that ends within a block, and one that is shorter than a block
            int count = Random().NextInt(4) == 0 ? TestUtil.NextInt(Random(), 1, 100) : TestUtil.NextInt(Random(), 200, 5000);
            long start = Random().NextInt(20);
            long[] numbers = Write(dir, "numbers" + bitsPerValue, bitsPerValue, count, start);
            using IndexInput input = dir.OpenInput("numbers" + bitsPerValue, IOContext.Default);
            IRandomAccessInput slice = input.GetRandomAccessSlice(0, input.Length);
            for (int round = 0; round < 4; round++)
            {
                DirectBlock.Reader reader = new DirectBlock.Reader(slice, bitsPerValue, start);
                for (int i = 0; i < 20; i++)
                {
                    int from = Random().NextInt(count);
                    switch (Random().NextInt(5))
                    {
                        case 0: // one after the other
                            for (int k = from; k < Math.Min(count, from + 700); k++) Same(numbers, reader, k);
                            break;
                        case 1: // with small gaps
                            for (int k = from; k < Math.Min(count, from + 900); k += 1 + Random().NextInt(4)) Same(numbers, reader, k);
                            break;
                        case 2: // with gaps large enough to leave a block
                            for (int k = from; k < count; k += 1 + Random().NextInt(150)) Same(numbers, reader, k);
                            break;
                        case 3: // backwards, and each twice
                            for (int k = from; k >= Math.Max(0, from - 200); k--)
                            {
                                Same(numbers, reader, k);
                                Same(numbers, reader, k);
                            }

                            break;
                        default: // anywhere
                            for (int k = 0; k < 100; k++) Same(numbers, reader, Random().NextInt(count));
                            break;
                    }
                }
            }
        }
    }

    public virtual void TestRanges()
    {
        using Directory dir = NewDirectory();
        IDocValuesRangeSupport support = new SimdVectorizationProvider().DocValuesRangeSupport;
        foreach (int bitsPerValue in DirectWriter.SupportedBitsPerValue)
        {
            // up to several times what is compared at once
            int count = TestUtil.NextInt(Random(), 1, Random().NextBoolean() ? 300 : 12000);
            long[] numbers = Write(dir, "ranges" + bitsPerValue, bitsPerValue, count, 0);
            using IndexInput input = dir.OpenInput("ranges" + bitsPerValue, IOContext.Default);
            IRandomAccessInput slice = input.GetRandomAccessSlice(0, input.Length);
            DirectBlock.Reader reader = new DirectBlock.Reader(slice, bitsPerValue, 0);
            for (int round = 0; round < 50; round++)
            {
                int from = Random().NextInt(count), to = TestUtil.NextInt(Random(), from, count), offset = Random().NextInt(from + 1);
                long a = Bound(numbers, bitsPerValue), b = Bound(numbers, bitsPerValue);
                FixedBitSet found = new FixedBitSet(count - offset);
                support.RangeIntoBitSet(reader, from, to, Math.Min(a, b), Math.Max(a, b), found, offset);
                for (int doc = offset; doc < count; doc++)
                    AssertEquals(doc >= from && doc < to && numbers[doc] >= Math.Min(a, b) && numbers[doc] <= Math.Max(a, b), found[doc - offset]);
            }
        }
    }

    // one of the numbers or next to it, the smallest or the largest of this width, or one that is not of this width
    private static long Bound(long[] numbers, int bitsPerValue)
    {
        long number = numbers[Random().NextInt(numbers.Length)], largest = bitsPerValue == 64 ? long.MaxValue : (1L << bitsPerValue) - 1;
        return Random().NextInt(12) switch
        {
            0 => 0,
            1 => largest,
            2 => long.MaxValue,
            3 => long.MinValue,
            4 => -1,
            5 => bitsPerValue == 64 ? number : largest + 1,
            6 => number == long.MaxValue ? number : number + 1,
            7 => number == long.MinValue ? number : number - 1,
            _ => number
        };
    }

    private static void Same(long[] numbers, LongValues reader, int index)
    {
        AssertEquals(numbers[index], reader[index]);
    }

    private static long[] Write(Directory dir, string name, int bitsPerValue, int count, long start)
    {
        long[] numbers = new long[count];
        using IndexOutput output = dir.CreateOutput(name, IOContext.Default);
        for (int i = 0; i < start; i++)
            output.WriteByte((byte)Random().NextInt(256));
        DirectWriter writer = DirectWriter.GetInstance(output, count, bitsPerValue);
        for (int i = 0; i < count; i++)
        {
            numbers[i] = bitsPerValue == 64 ? Random().NextInt64() : Random().NextInt64() & (1L << bitsPerValue) - 1;
            writer.Add(numbers[i]);
        }

        writer.Finish();
        return numbers;
    }
}
