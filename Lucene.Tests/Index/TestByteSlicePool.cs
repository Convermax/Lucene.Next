using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestByteSlicePool : LuceneTestCase
{
    public virtual void TestAllocKnownSizeSlice()
    {
        Counter bytesUsed = Counter.NewCounter();
        ByteBlockPool blockPool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        blockPool.NextBuffer();
        ByteSlicePool slicePool = new ByteSlicePool(blockPool);
        for (int i = 0; i < 100; i++)
        {
            int size;
            if (Random().NextBoolean())
            {
                size = TestUtil.NextInt(Random(), 100, 1000);
            }
            else
            {
                size = TestUtil.NextInt(Random(), 50000, 100000);
            }

            byte[] randomData = new byte[size];
            Random().NextBytes(randomData);
            int upto = slicePool.NewSlice(ByteSlicePool.FirstLevelSize);
            for (int offset = 0; offset < size;)
            {
                if ((blockPool.Buffer[upto] & 16) == 0)
                {
                    blockPool.Buffer[upto++] = randomData[offset++];
                }
                else
                {
                    int offsetAndLength = slicePool.AllocKnownSizeSlice(blockPool.Buffer, upto);
                    int sliceLength = offsetAndLength & 0xff;
                    upto = offsetAndLength >> 8;
                    AssertNotEquals(0, blockPool.Buffer[upto + sliceLength - 1]);
                    AssertEquals(0, blockPool.Buffer[upto]);
                    int writeLength = Math.Min(sliceLength - 1, size - offset);
                    Array.Copy(randomData, offset, blockPool.Buffer, upto, writeLength);
                    offset += writeLength;
                    upto += writeLength;
                }
            }
        }
    }

    public virtual void TestAllocLargeSlice()
    {
        ByteBlockPool blockPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        ByteSlicePool slicePool = new ByteSlicePool(blockPool);
        AssertEquals(0, slicePool.NewSlice(ByteBlockPool.ByteBlockSize));
        AssertArrayEquals(blockPool.Buffer, blockPool.GetBuffer(0));
        blockPool.NextBuffer();
        AssertThrows(typeof(ArgumentException), () => slicePool.NewSlice(ByteBlockPool.ByteBlockSize + 1));
    }

    /// <summary>
    /// Create a random byte array and write it to a {@link ByteSlicePool} one slice at a time.
    /// </summary>
    internal class SliceWriter
    {
        internal bool hasStarted = false;
        internal ByteBlockPool blockPool;
        internal ByteSlicePool slicePool;
        internal int size;
        internal byte[] randomData;
        internal int dataOffset;
        internal byte[] slice;
        internal int sliceLength;
        internal int sliceOffset;
        internal int firstSliceOffset;
        internal byte[] firstSlice;
        internal SliceWriter(ByteSlicePool slicePool)
        {
            this.slicePool = slicePool;
            this.blockPool = slicePool.Pool;
            if (Random().NextBoolean())
            {
                // size < ByteBlockPool.ByteBlockSize
                size = TestUtil.NextInt(Random(), 100, 1000);
            }
            else
            {
                // size > ByteBlockPool.ByteBlockSize
                size = TestUtil.NextInt(Random(), 50000, 100000);
            }

            randomData = new byte[size];
            Random().NextBytes(randomData);
        }

        /// <summary>
        /// Write the next slice of data.
        /// </summary>
        /// <returns>true if we wrote a slice and false if we're out of data to write</returns>
        internal virtual bool WriteSlice()
        {
            // The first slice is special
            if (hasStarted == false)
            {
                // Offset into the data buffer
                dataOffset = 0;
                sliceLength = ByteSlicePool.FirstLevelSize;
                sliceOffset = slicePool.NewSlice(sliceLength);
                // We will need this later
                firstSliceOffset = sliceOffset;
                // We will need this later
                firstSlice = blockPool.Buffer;
                slice = firstSlice;
                int writeLengthInitial = Math.Min(size, sliceLength - 1);
                Array.Copy(randomData, dataOffset, blockPool.Buffer, sliceOffset, writeLengthInitial);
                dataOffset += writeLengthInitial;
                hasStarted = true;
                return true;
            }

            // Have we written everything?
            if (dataOffset == size)
            {
                return false;
            }

            // No, write more
            int offsetAndLength = slicePool.AllocKnownSizeSlice(slice, sliceOffset + sliceLength - 1);
            slice = blockPool.Buffer;
            sliceLength = offsetAndLength & 0xff;
            sliceOffset = offsetAndLength >> 8;
            int writeLength = Math.Min(size - dataOffset, sliceLength - 1);
            Array.Copy(randomData, dataOffset, slice, sliceOffset, writeLength);
            dataOffset += writeLength;
            return true;
        }
    }

    /// <summary>
    /// Read a sequence of slices into a byte array.
    /// </summary>
    internal class SliceReader
    {
        internal bool hasStarted = false;
        internal ByteBlockPool blockPool;
        internal ByteSlicePool slicePool;
        internal int size;
        internal byte[] readData;
        internal int dataOffset;
        internal int sliceLength;
        internal int sliceOffset;
        internal byte[] slice;
        internal int sliceSizeIdx;
        internal SliceReader(ByteSlicePool slicePool, int size, int firstSliceOffset, byte[] firstSlice)
        {
            this.slicePool = slicePool;
            this.blockPool = slicePool.Pool;
            this.size = size;
            this.sliceOffset = firstSliceOffset;
            this.slice = firstSlice;
            readData = new byte[size];
        }

        /// <summary>
        /// Read the next slice of data.
        /// </summary>
        /// <returns>true if we read a slice and false if we'd already read the entire sequence of slices</returns>
        internal virtual bool ReadSlice()
        {
            // The first slice is special
            if (hasStarted == false)
            {
                dataOffset = 0;
                // Index into LevelSizeArray, allowing us to find the size of the current slice
                sliceSizeIdx = 0;
                // 4 bytes are for the offset to the next slice, we can't use them for data
                sliceLength = ByteSlicePool.LevelSizeArray[sliceSizeIdx] - 4;
                int readLengthInitial;
                if (dataOffset + sliceLength + 3 >= size)
                {
                    // We are reading the last slice, there is no more offset, just a byte for the level
                    readLengthInitial = size - dataOffset;
                }
                else
                {
                    readLengthInitial = sliceLength;
                }

                Array.Copy(slice, sliceOffset, readData, dataOffset, readLengthInitial);
                dataOffset += readLengthInitial;
                sliceSizeIdx = Math.Min(sliceSizeIdx + 1, ByteSlicePool.LevelSizeArray.Length - 1);
                hasStarted = true;
                return true;
            }

            // Have we read everything?
            if (dataOffset == size)
            {
                return false;
            }

            // No, read more
            int globalSliceOffset = (int)BitUtil.VhLeInt.Get(slice, sliceOffset + sliceLength);
            slice = blockPool.GetBuffer(globalSliceOffset / ByteBlockPool.ByteBlockSize);
            sliceOffset = globalSliceOffset % ByteBlockPool.ByteBlockSize;
            sliceLength = ByteSlicePool.LevelSizeArray[sliceSizeIdx] - 4;
            int readLength;
            if (dataOffset + sliceLength + 3 >= size)
            {
                // We are reading the last slice, there is no more offset, just a byte for the level
                readLength = size - dataOffset;
            }
            else
            {
                readLength = sliceLength;
            }

            Array.Copy(slice, sliceOffset, readData, dataOffset, readLength);
            dataOffset += readLength;
            sliceSizeIdx = Math.Min(sliceSizeIdx + 1, ByteSlicePool.LevelSizeArray.Length - 1);
            return true;
        }
    }

    /// <summary>
    /// Run multiple slice writers, creating interleaved slices. Read the slices afterwards and check
    /// that we read back the same data we wrote.
    /// </summary>
    public virtual void TestRandomInterleavedSlices()
    {
        ByteBlockPool blockPool = new ByteBlockPool(new RecyclingByteBlockAllocator());
        ByteSlicePool slicePool = new ByteSlicePool(blockPool);
        int nIterations = TestUtil.NextInt(Random(), 1, 3); // 1-3 iterations with buffer resets in between
        for (int iter = 0; iter < nIterations; iter++)
        {
            // 2 or 3 writers and readers
            int n = TestUtil.NextInt(Random(), 2, 3);
            SliceWriter[] sliceWriters = new SliceWriter[n];
            SliceReader[] sliceReaders = new SliceReader[n];
            // Init slice writers
            for (int i = 0; i < n; i++)
            {
                sliceWriters[i] = new SliceWriter(slicePool);
            }

            // Write slices
            while (true)
            {
                int i = Random().NextInt(n);
                bool succeeded = sliceWriters[i].WriteSlice();
                if (succeeded == false)
                {
                    for (int j = 0; j < n; j++)
                    {
                        while (sliceWriters[j].WriteSlice())
                        {
                        }
                    }

                    break;
                }
            }

            // Init slice readers
            for (int i = 0; i < n; i++)
            {
                sliceReaders[i] = new SliceReader(slicePool, sliceWriters[i].size, sliceWriters[i].firstSliceOffset, sliceWriters[i].firstSlice);
            }

            // Read slices
            while (true)
            {
                int i = Random().NextInt(n);
                bool succeeded = sliceReaders[i].ReadSlice();
                if (succeeded == false)
                {
                    for (int j = 0; j < n; j++)
                    {
                        while (sliceReaders[j].ReadSlice())
                        {
                        }
                    }

                    break;
                }
            }

            // Compare written data with read data
            for (int i = 0; i < n; i++)
            {
                AssertArrayEquals(sliceWriters[i].randomData, sliceReaders[i].readData);
            }

            // We don't rely on the buffers being filled with zeros because the SliceWriter keeps the
            // slice length as state, but ByteSlicePool.allocKnownSizeSlice asserts on zeros in the
            // buffer.
            blockPool.Reset(true, Random().NextBoolean());
        }
    }
}
