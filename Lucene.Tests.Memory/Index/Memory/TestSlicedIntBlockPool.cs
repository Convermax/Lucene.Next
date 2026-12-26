using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index.Memory;

public class TestSlicedIntBlockPool : LuceneTestCaseJupiter
{
    public virtual void TestSingleWriterReader()
    {
        Random random = Random();
        Counter bytesUsed = Counter.NewCounter();
        MemoryIndex.SlicedIntBlockPool slicedIntBlockPool = new MemoryIndex.SlicedIntBlockPool(new ByteTrackingAllocator(bytesUsed));

        for (int j = 0; j < 2; j++)
        {
            MemoryIndex.SlicedIntBlockPool.SliceWriter writer = new MemoryIndex.SlicedIntBlockPool.SliceWriter(slicedIntBlockPool);
            int start = writer.StartNewSlice();
            int num = AtLeast(random, 100);
            for (int i = 0; i < num; i++)
            {
                writer.WriteInt(i);
            }

            int upto = writer.CurrentOffset;
            MemoryIndex.SlicedIntBlockPool.SliceReader reader = new MemoryIndex.SlicedIntBlockPool.SliceReader(slicedIntBlockPool);
            reader.Reset(start, upto);
            for (int i = 0; i < num; i++)
            {
                AssertEquals(i, reader.ReadInt());
            }

            AssertTrue(reader.EndOfSlice());
            if (random.NextBoolean())
            {
                slicedIntBlockPool.Reset(true, false);
                AssertEquals(0, bytesUsed.Get());
            }
            else
            {
                slicedIntBlockPool.Reset(true, true);
                AssertEquals(IntBlockPool.IntBlockSize * sizeof(int), bytesUsed.Get());
            }
        }
    }

    public virtual void TestMultipleWriterReader()
    {
        Random random = Random();
        Counter bytesUsed = Counter.NewCounter();
        MemoryIndex.SlicedIntBlockPool slicedIntBlockPool = new MemoryIndex.SlicedIntBlockPool(new ByteTrackingAllocator(bytesUsed));
        for (int j = 0; j < 2; j++)
        {
            IList<StartEndAndValues> holders = new List<StartEndAndValues>();
            int num = AtLeast(random, 4);
            for (int i = 0; i < num; i++)
            {
                holders.Add(new StartEndAndValues(random.NextInt(1000)));
            }

            MemoryIndex.SlicedIntBlockPool.SliceWriter writer = new MemoryIndex.SlicedIntBlockPool.SliceWriter(slicedIntBlockPool);
            MemoryIndex.SlicedIntBlockPool.SliceReader reader = new MemoryIndex.SlicedIntBlockPool.SliceReader(slicedIntBlockPool);

            int numValuesToWrite = AtLeast(random, 10000);
            for (int i = 0; i < numValuesToWrite; i++)
            {
                StartEndAndValues values = holders[random.NextInt(holders.Count)];
                if (values.valueCount == 0)
                {
                    values.start = writer.StartNewSlice();
                }
                else
                {
                    writer.Reset(values.end);
                }

                writer.WriteInt(values.NextValue());
                values.end = writer.CurrentOffset;
                if (random.NextInt(5) == 0)
                {
                    // pick one and reader the ints
                    AssertReader(reader, holders[random.NextInt(holders.Count)]);
                }
            }

            while (holders.Count > 0)
            {
                int idx = random.NextInt(holders.Count);
                StartEndAndValues values = holders[idx];
                holders.RemoveAt(idx);
                AssertReader(reader, values);
            }

            if (random.NextBoolean())
            {
                slicedIntBlockPool.Reset(true, false);
                AssertEquals(0, bytesUsed.Get());
            }
            else
            {
                slicedIntBlockPool.Reset(true, true);
                AssertEquals(IntBlockPool.IntBlockSize * sizeof(int), bytesUsed.Get());
            }
        }
    }

    private class ByteTrackingAllocator : IntBlockPool.Allocator
    {
        private readonly Counter bytesUsed;
        private readonly int blockSize;

        public ByteTrackingAllocator(Counter bytesUsed) : this(IntBlockPool.IntBlockSize, bytesUsed)
        {
        }

        public ByteTrackingAllocator(int blockSize, Counter bytesUsed) : base(blockSize)
        {
            this.blockSize = blockSize;
            this.bytesUsed = bytesUsed;
        }

        public override int[] GetIntBlock()
        {
            bytesUsed.AddAndGet(blockSize * sizeof(int));
            return new int[blockSize];
        }

        public override void RecycleIntBlocks(int[][] blocks, int start, int end)
        {
            bytesUsed.AddAndGet(-((end - start) * blockSize * sizeof(int)));
        }
    }

    private void AssertReader(MemoryIndex.SlicedIntBlockPool.SliceReader reader, StartEndAndValues values)
    {
        reader.Reset(values.start, values.end);
        for (int i = 0; i < values.valueCount; i++)
        {
            AssertEquals(values.valueOffset + i, reader.ReadInt());
        }

        AssertTrue(reader.EndOfSlice());
    }

    private class StartEndAndValues
    {
        internal int valueOffset;
        internal int valueCount;
        internal int start;
        internal int end;

        public StartEndAndValues(int valueOffset)
        {
            this.valueOffset = valueOffset;
        }

        public virtual int NextValue()
        {
            return valueOffset + valueCount++;
        }
    }
}
