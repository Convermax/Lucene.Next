using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene104;

public class TestForUtil : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        int iterations = RandomNumbers.RandomIntBetween(Random(), 50, 1000);
        int[] values = new int[iterations * ForUtil.BlockSize];
        for (int i = 0; i < iterations; ++i)
        {
            int bpv = TestUtil.NextInt(Random(), 1, 31);
            for (int j = 0; j < ForUtil.BlockSize; ++j)
            {
                values[i * ForUtil.BlockSize + j] = RandomNumbers.RandomIntBetween(Random(), 0, (int)PackedInts.MaxValue(bpv));
            }
        }

        Directory d = new ByteBuffersDirectory();
        long endPointer;
        {
            // encode
            IndexOutput @out = d.CreateOutput("test.bin", IOContext.Default);
            ForUtil forUtil = new ForUtil();
            for (int i = 0; i < iterations; ++i)
            {
                int[] source = new int[ForUtil.BlockSize];
                long or = 0;
                for (int j = 0; j < ForUtil.BlockSize; ++j)
                {
                    source[j] = values[i * ForUtil.BlockSize + j];
                    or |= source[j];
                }

                int bpv = PackedInts.BitsRequired(or);
                @out.WriteByte((byte)bpv);
                forUtil.Encode(source, bpv, @out);
            }

            endPointer = @out.GetFilePointer();
            @out.Dispose();
        }

        {
            // decode
            IndexInput @in = d.OpenInput("test.bin", IOContext.Readonce);
            PostingDecodingUtil pdu = Lucene104PostingsReader.vectorizationProvider.NewPostingDecodingUtil(@in);
            ForUtil forUtil = new ForUtil();
            for (int i = 0; i < iterations; ++i)
            {
                int bitsPerValue = @in.ReadByte();
                long currentFilePointer = @in.GetFilePointer();
                int[] restored = new int[ForUtil.BlockSize];
                forUtil.Decode(bitsPerValue, pdu, restored);
                int[] ints = new int[ForUtil.BlockSize];
                for (int j = 0; j < ForUtil.BlockSize; ++j)
                {
                    ints[j] = checked((int)restored[j]);
                }

                AssertArrayEquals(Arrays.ToString(ints), ArrayUtil.CopyOfSubArray(values, i * ForUtil.BlockSize, (i + 1) * ForUtil.BlockSize), ints);
                AssertEquals(ForUtil.NumBytes(bitsPerValue), @in.GetFilePointer() - currentFilePointer);
            }

            AssertEquals(endPointer, @in.GetFilePointer());
            @in.Dispose();
        }

        d.Dispose();
    }
}
