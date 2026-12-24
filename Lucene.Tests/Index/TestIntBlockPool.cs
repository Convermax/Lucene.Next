using J2N;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Util.IntBlockPool;

namespace Lucene.Index;

public class TestIntBlockPool : LuceneTestCase
{
    public virtual void TestWriteReadReset()
    {
        IntBlockPool pool = new IntBlockPool(new IntBlockPool.DirectAllocator());
        pool.NextBuffer();
        // Write <count> consecutive ints to the buffer, possibly allocating a new buffer
        int count = Random().NextInt(2 * INT_BLOCK_SIZE);
        for (int i = 0; i < count; i++)
        {
            if (pool.intUpto == INT_BLOCK_SIZE)
            {
                pool.NextBuffer();
            }

            pool.buffer[pool.intUpto++] = i;
        }

        // Check that all the ints are present in th buffer pool
        for (int i = 0; i < count; i++)
        {
            AssertEquals(i, pool.buffers[i / INT_BLOCK_SIZE][i % INT_BLOCK_SIZE]);
        }

        // Reset without filling with zeros and check that the first buffer still has the ints
        count = Math.Min(count, INT_BLOCK_SIZE);
        pool.Reset(false, true);
        for (int i = 0; i < count; i++)
        {
            AssertEquals(i, pool.buffers[0][i]);
        }

        // Reset and fill with zeros, then check there is no data left
        pool.intUpto = count;
        pool.Reset(true, true);
        for (int i = 0; i < count; i++)
        {
            AssertEquals(0, pool.buffers[0][i]);
        }
    }

    public virtual void TestTooManyAllocs()
    {
        // Use a mock allocator that doesn't waste memory
        IntBlockPool pool = new IntBlockPool(new AnonymousLuceneUtilIntBlockPoolAllocator(0));
        pool.NextBuffer();
        bool throwsException = false;
        for (int i = 0; i < int.MaxValue / INT_BLOCK_SIZE + 1; i++)
        {
            try
            {
                pool.NextBuffer();
            }
            catch (ArithmeticException _)
            {
                // The offset overflows on the last attempt to call nextBuffer()
                throwsException = true;
                break;
            }
        }

        AssertTrue(throwsException);
        AssertTrue(pool.intOffset + INT_BLOCK_SIZE < pool.intOffset);
    }

    private sealed class AnonymousLuceneUtilIntBlockPoolAllocator : IntBlockPool.Allocator
    {
        internal readonly int[] buffer = new int[0];

        public AnonymousLuceneUtilIntBlockPoolAllocator(int blockSize) : base(blockSize)
        {
        }

        public override void RecycleIntBlocks(int[][] blocks, int start, int end)
        {
        }

        public override int[] GetIntBlock()
        {
            return buffer;
        }
    }
}
