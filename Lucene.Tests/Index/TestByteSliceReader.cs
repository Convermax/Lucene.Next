using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestByteSliceReader : LuceneTestCase, IDisposable
{
    private static byte[] RandomData;
    private static ByteBlockPool BlockPool;
    private static int BlockPoolEnd;
    public TestByteSliceReader()
    {
        int len = AtLeast(100);
        RandomData = new byte[len];
        Random().NextBytes(RandomData);
        BlockPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        BlockPool.NextBuffer();
        ByteSlicePool slicePool = new ByteSlicePool(BlockPool);
        byte[] buffer = BlockPool.buffer;
        int upto = slicePool.NewSlice(ByteSlicePool.FirstLevelSize);
        foreach (byte randomByte in RandomData)
        {
            if ((buffer[upto] & 16) != 0)
            {
                upto = slicePool.AllocSlice(buffer, upto);
                buffer = BlockPool.buffer;
            }

            buffer[upto++] = randomByte;
        }

        BlockPoolEnd = upto;
    }

    public override void Dispose()
    {
        RandomData = null;
        BlockPool = null;
        base.Dispose();
    }

    public virtual void TestReadByte()
    {
        ByteSliceReader sliceReader = new ByteSliceReader();
        sliceReader.Init(BlockPool, 0, BlockPoolEnd);
        foreach (byte expected in RandomData)
        {
            AssertEquals(expected, sliceReader.ReadByte());
        }
    }

    public virtual void TestSkipBytes()
    {
        Random random = Random();
        ByteSliceReader sliceReader = new ByteSliceReader();
        int maxSkipTo = RandomData.Length - 1;
        int iterations = AtLeast(random, 10);
        for (int i = 0; i < iterations; i++)
        {
            sliceReader.Init(BlockPool, 0, BlockPoolEnd);
            // skip random chunks of bytes until exhausted
            for (int curr = 0; curr < maxSkipTo;)
            {
                int skipTo = TestUtil.NextInt(random, curr, maxSkipTo);
                int step = skipTo - curr;
                sliceReader.SkipBytes(step);
                AssertEquals(RandomData[skipTo], sliceReader.ReadByte());
                // +1 for read byte
                curr = skipTo + 1;
            }
        }
    }
}
