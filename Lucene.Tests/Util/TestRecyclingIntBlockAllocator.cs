using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestRecyclingIntBlockAllocator : LuceneTestCase
{
    /// <summary>
    /// </summary>
    public TestRecyclingIntBlockAllocator()
    {
    }

    private RecyclingIntBlockAllocator NewAllocator()
    {
        return new RecyclingIntBlockAllocator(1 << (2 + Random().NextInt(15)), Random().NextInt(97), Counter.NewCounter());
    }

    public virtual void TestAllocate()
    {
        RecyclingIntBlockAllocator allocator = NewAllocator();
        HashSet<int[]> set = new HashSet<int[]>();
        int[] block = allocator.GetIntBlock();
        set.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int num = AtLeast(97);
        for (int i = 0; i < num; i++)
        {
            block = allocator.GetIntBlock();
            AssertNotNull(block);
            AssertEquals(size, block.Length);
            AssertTrue("block is returned twice", set.Add(block));
            // zero based + 1
            AssertEquals(4 * size * (i + 2), allocator.BytesUsed());
            AssertEquals(0, allocator.NumBufferedBlocks());
        }
    }

    public virtual void TestAllocateAndRecycle()
    {
        RecyclingIntBlockAllocator allocator = NewAllocator();
        HashSet<int[]> allocated = new HashSet<int[]>();
        int[] block = allocator.GetIntBlock();
        allocated.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int numIters = AtLeast(97);
        for (int i = 0; i < numIters; i++)
        {
            int num = 1 + Random().NextInt(39);
            for (int j = 0; j < num; j++)
            {
                block = allocator.GetIntBlock();
                AssertNotNull(block);
                AssertEquals(size, block.Length);
                AssertTrue("block is returned twice", allocated.Add(block));
                AssertEquals(4 * size * (allocated.Count + allocator.NumBufferedBlocks()), allocator.BytesUsed());
            }

            int[][] array = allocated.ToArray();
            int begin = Random().NextInt(array.Length);
            int end = begin + Random().NextInt(array.Length - begin);
            IList<int[]> selected = new List<int[]>();
            for (int j = begin; j < end; j++)
            {
                selected.Add(array[j]);
            }

            allocator.RecycleIntBlocks(array, begin, end);
            for (int j = begin; j < end; j++)
            {
                AssertNull(array[j]);
                int[] b = selected.Remove(0);
                AssertTrue(allocated.Remove(b));
            }
        }
    }

    public virtual void TestAllocateAndFree()
    {
        RecyclingIntBlockAllocator allocator = NewAllocator();
        HashSet<int[]> allocated = new HashSet<int[]>();
        int freeButAllocated = 0;
        int[] block = allocator.GetIntBlock();
        allocated.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int numIters = AtLeast(97);
        for (int i = 0; i < numIters; i++)
        {
            int num = 1 + Random().NextInt(39);
            for (int j = 0; j < num; j++)
            {
                block = allocator.GetIntBlock();
                freeButAllocated = Math.Max(0, freeButAllocated - 1);
                AssertNotNull(block);
                AssertEquals(size, block.Length);
                AssertTrue("block is returned twice", allocated.Add(block));
                AssertEquals("" + (4 * size * (allocated.Count + allocator.NumBufferedBlocks()) - allocator.BytesUsed()), 4 * size * (allocated.Count + allocator.NumBufferedBlocks()), allocator.BytesUsed());
            }

            int[][] array = allocated.ToArray();
            int begin = Random().NextInt(array.Length);
            int end = begin + Random().NextInt(array.Length - begin);
            for (int j = begin; j < end; j++)
            {
                int[] b = array[j];
                AssertTrue(allocated.Remove(b));
            }

            allocator.RecycleIntBlocks(array, begin, end);
            for (int j = begin; j < end; j++)
            {
                AssertNull(array[j]);
            }

            // randomly free blocks
            int numFreeBlocks = allocator.NumBufferedBlocks();
            int freeBlocks = allocator.FreeBlocks(Random().NextInt(7 + allocator.MaxBufferedBlocks()));
            AssertEquals(allocator.NumBufferedBlocks(), numFreeBlocks - freeBlocks);
        }
    }
}
