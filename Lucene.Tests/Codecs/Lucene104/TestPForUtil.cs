using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene104;

public class TestPForUtil : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        int iterations = RandomNumbers.RandomIntBetween(Random(), 50, 1000);
        int[] values = CreateTestData(iterations, 31);
        Directory d = new ByteBuffersDirectory();
        long endPointer = EncodeTestData(iterations, values, d);
        IndexInput @in = d.OpenInput("test.bin", IOContext.Readonce);
        PostingDecodingUtil pdu = Lucene104PostingsReader.vectorizationProvider.NewPostingDecodingUtil(@in);
        PForUtil pforUtil = new PForUtil(new ForUtil());
        for (int i = 0; i < iterations; ++i)
        {
            if (Random().NextInt(5) == 0)
            {
                PForUtil.Skip(@in);
                continue;
            }

            int[] restored = new int[ForUtil.BlockSize];
            pforUtil.Decode(pdu, restored);
            int[] ints = new int[ForUtil.BlockSize];
            for (int j = 0; j < ForUtil.BlockSize; ++j)
            {
                ints[j] = checked((int)restored[j]);
            }

            AssertArrayEquals(Arrays.ToString(ints), ArrayUtil.CopyOfSubArray(values, i * ForUtil.BlockSize, (i + 1) * ForUtil.BlockSize), ints);
        }

        AssertEquals(endPointer, @in.GetFilePointer());
        @in.Dispose();
        d.Dispose();
    }

    private int[] CreateTestData(int iterations, int maxBpv)
    {
        int[] values = new int[iterations * ForUtil.BlockSize];
        for (int i = 0; i < iterations; ++i)
        {
            int bpv = TestUtil.NextInt(Random(), 0, maxBpv);
            for (int j = 0; j < ForUtil.BlockSize; ++j)
            {
                values[i * ForUtil.BlockSize + j] = RandomNumbers.RandomIntBetween(Random(), 0, (int)PackedInts.MaxValue(bpv));
                if (Random().NextInt(100) == 0)
                {
                    int exceptionBpv;
                    if (Random().NextInt(10) == 0)
                    {
                        exceptionBpv = Math.Min(bpv + TestUtil.NextInt(Random(), 9, 16), maxBpv);
                    }
                    else
                    {
                        exceptionBpv = Math.Min(bpv + TestUtil.NextInt(Random(), 1, 8), maxBpv);
                    }

                    values[i * ForUtil.BlockSize + j] |= Random().NextInt(1 << (exceptionBpv - bpv)) << bpv;
                }
            }
        }

        return values;
    }

    private long EncodeTestData(int iterations, int[] values, Directory d)
    {
        IndexOutput @out = d.CreateOutput("test.bin", IOContext.Default);
        PForUtil pforUtil = new PForUtil(new ForUtil());
        for (int i = 0; i < iterations; ++i)
        {
            int[] source = new int[ForUtil.BlockSize];
            for (int j = 0; j < ForUtil.BlockSize; ++j)
            {
                source[j] = values[i * ForUtil.BlockSize + j];
            }

            pforUtil.Encode(source, @out);
        }

        long endPointer = @out.GetFilePointer();
        @out.Dispose();
        return endPointer;
    }
}
