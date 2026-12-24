using J2N;
using J2N.Threading.Atomic;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Store;

public sealed class TestByteBuffersDataOutput : BaseDataOutputTestCase<ByteBuffersDataOutput>
{
    protected override ByteBuffersDataOutput NewInstance()
    {
        return new ByteBuffersDataOutput();
    }

    protected override byte[] ToBytes(ByteBuffersDataOutput instance)
    {
        return instance.ToArrayCopy();
    }

    public void TestReuse()
    {
        AtomicInt32 allocations = new AtomicInt32(0);
        ByteBuffersDataOutput.ByteBufferRecycler reuser = new ByteBuffersDataOutput.ByteBufferRecycler(((size) =>
        {
            allocations.IncrementAndGet();
            return Special.ByteBuffer.Allocate(size);
        }));
        ByteBuffersDataOutput o = new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, reuser.Allocate, reuser.Reuse);
        // Add some random data first.
        int genSeed = Random().NextInt();
        int addCount = TestUtil.NextInt(Random(), 1000, 5000);
        AddRandomData(o, new Random(genSeed), addCount);
        byte[] data = o.ToArrayCopy();
        // Use the same sequence over reused instance.
        int expectedAllocationCount = allocations.Get();
        o.Reset();
        AddRandomData(o, new Random(genSeed), addCount);
        AssertEquals(expectedAllocationCount, allocations.Get());
        AssertArrayEquals(data, o.ToArrayCopy());
    }

    public void TestConstructorWithExpectedSize()
    {
        {
            ByteBuffersDataOutput o = new ByteBuffersDataOutput(0);
            o.WriteByte((byte)(0));
            AssertEquals(1 << ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, o.ToBufferList()[0].Capacity);
        }

        {
            long MB = 1024 * 1024;
            long expectedSize = TestUtil.NextLong(Random(), MB, MB * 1024);
            ByteBuffersDataOutput o = new ByteBuffersDataOutput(expectedSize);
            o.WriteByte((byte)(0));
            int cap = o.ToBufferList()[0].Capacity;
            AssertTrue((cap >> 1) * ByteBuffersDataOutput.MAX_BLOCKS_BEFORE_BLOCK_EXPANSION < expectedSize);
            AssertTrue("cap=" + cap + ", exp=" + expectedSize, (cap) * ByteBuffersDataOutput.MAX_BLOCKS_BEFORE_BLOCK_EXPANSION >= expectedSize);
        }
    }

    public void TestIllegalMinBitsPerBlock()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new ByteBuffersDataOutput(ByteBuffersDataOutput.LIMIT_MIN_BITS_PER_BLOCK - 1, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, ByteBuffersDataOutput.NO_REUSE);
        }));
    }

    public void TestIllegalMaxBitsPerBlock()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.LIMIT_MAX_BITS_PER_BLOCK + 1, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, ByteBuffersDataOutput.NO_REUSE);
        }));
    }

    public void TestIllegalBitsPerBlockRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new ByteBuffersDataOutput(20, 19, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, ByteBuffersDataOutput.NO_REUSE);
        }));
    }

    public void TestNullAllocator()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, null, ByteBuffersDataOutput.NO_REUSE);
        }));
    }

    public void TestNullRecycler()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, null);
        }));
    }

    public void TestSanity()
    {
        ByteBuffersDataOutput o = NewInstance();
        AssertEquals(0, o.Size());
        AssertEquals(0, o.ToArrayCopy().Length);
        AssertEquals(0, o.RamBytesUsed());
        o.WriteByte((byte)(1));
        AssertEquals(1, o.Size());
        AssertTrue(o.RamBytesUsed() > 0);
        AssertArrayEquals(new byte[] { 1 }, o.ToArrayCopy());
        o.WriteBytes(new byte[] { 2, 3, 4 }, 3);
        AssertEquals(4, o.Size());
        AssertArrayEquals(new byte[] { 1, 2, 3, 4 }, o.ToArrayCopy());
    }

    public void TestWriteByteBuffer()
    {
        ByteBuffersDataOutput o = new ByteBuffersDataOutput();
        byte[] bytes = new byte[1024 * 8 + 10];
        Random().NextBytes(bytes);
        Special.ByteBuffer src = Special.ByteBuffer.Wrap(bytes);
        int offset = TestUtil.NextInt(Random(), 0, 100);
        int len = bytes.Length - offset;
        src.Position = (offset);
        src.Limit = (offset + len);
        o.WriteBytes(src);
        AssertEquals(len, o.Size());
        DummyAssert.AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytes, offset, offset + len), o.ToArrayCopy());
    }

    public void TestLargeArrayAdd()
    {
        ByteBuffersDataOutput o = new ByteBuffersDataOutput();
        int MB = 1024 * 1024;
        byte[] bytes;
        if (LuceneTestCase.TEST_NIGHTLY)
        {
            bytes = new byte[TestUtil.NextInt(Random(), 5 * MB, 15 * MB)];
        }
        else
        {
            bytes = new byte[TestUtil.NextInt(Random(), MB / 2, MB)];
        }

        Random().NextBytes(bytes);
        int offset = TestUtil.NextInt(Random(), 0, 100);
        int len = bytes.Length - offset;
        o.WriteBytes(bytes, offset, len);
        AssertEquals(len, o.Size());
        DummyAssert.AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytes, offset, offset + len), o.ToArrayCopy());
    }

    public void TestWriteLongStringUnpairedHighSurrogateBeforePair()
    {
        string s = "a".Repeat(1022) + "\uD83D" + "\uD83D\uDE00" + "b".Repeat(2000);
        AssertWriteStringMatchesBytesRef(s);
    }

    public void TestWriteLongStringRandomSurrogates()
    {
        Random r = Random();
        char[] alphabet = new char[] { 'a', '\u00e9', '\u4e2d', '\uD83D', '\uDE00', '\uD800', '\uDFFF' };
        char[] chars = new char[TestUtil.NextInt(r, 1025, 5000)];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = alphabet[r.NextInt(alphabet.Length)];
        }

        AssertWriteStringMatchesBytesRef(new string(chars));
    }

    private static void AssertWriteStringMatchesBytesRef(string s)
    {
        BytesRef expected = new BytesRef(s);
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        @out.WriteString(s);

        ByteBuffersDataInput @in = @out.ToDataInput();
        AssertEquals(expected.length, @in.ReadVInt());
        byte[] actual = new byte[expected.length];
        @in.ReadBytes(actual, 0, actual.Length);
        AssertEquals(expected, new BytesRef(actual));
    }

    public void TestCopyBytesOnHeap()
    {
        byte[] bytes = new byte[1024 * 8 + 10];
        Random().NextBytes(bytes);
        int offset = TestUtil.NextInt(Random(), 0, 100);
        int len = bytes.Length - offset;
        ByteArrayDataInput @in = new ByteArrayDataInput(bytes, offset, len);
        ByteBuffersDataOutput o = new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, ByteBuffersDataOutput.NO_REUSE);
        o.CopyBytes(@in, len);
        DummyAssert.AssertArrayEquals(o.ToArrayCopy(), ArrayUtil.CopyOfSubArray(bytes, offset, offset + len));
    }

    public void TestCopyBytesOnDirectByteBuffer()
    {
        byte[] bytes = new byte[1024 * 8 + 10];
        Random().NextBytes(bytes);
        int offset = TestUtil.NextInt(Random(), 0, 100);
        int len = bytes.Length - offset;
        ByteArrayDataInput @in = new ByteArrayDataInput(bytes, offset, len);
        ByteBuffersDataOutput o = new ByteBuffersDataOutput(ByteBuffersDataOutput.DEFAULT_MIN_BITS_PER_BLOCK, ByteBuffersDataOutput.DEFAULT_MAX_BITS_PER_BLOCK, Special.ByteBuffer.Allocate, ByteBuffersDataOutput.NO_REUSE);
        o.CopyBytes(@in, len);
        DummyAssert.AssertArrayEquals(o.ToArrayCopy(), ArrayUtil.CopyOfSubArray(bytes, offset, offset + len));
    }

    public void TestCopyBytesOver2GBOnHeap()
    {
        CheckCopyBytesOver2GB(false);
    }

    public void TestCopyBytesOver2GBOnDirectByteBuffer()
    {
        CheckCopyBytesOver2GB(true);
    }

    /// <summary>
    /// Copies more than 2GB without actually holding that much data: the input is a mock that only
    /// counts the bytes it was asked for and all the blocks of the output are views over the same,
    /// small buffer.
    /// </summary>
    private void CheckCopyBytesOver2GB(bool direct)
    {
        int blockBits = 20;
        int blockSize = 1 << blockBits;
        Special.ByteBuffer shared = direct ? Special.ByteBuffer.Allocate(blockSize) : Special.ByteBuffer.Wrap(new byte[blockSize]);

        ByteBuffersDataOutput o = new ByteBuffersDataOutput(blockBits, blockBits, size =>
        {
            Special.ByteBuffer block = shared.Duplicate();
            block.Limit = size;
            return block;
        }, ByteBuffersDataOutput.NO_REUSE);

        long[] bytesRead = new long[1];
        DataInput @in = new AnonymousDataInput(bytesRead);

        // Start in the middle of a block.
        int prefix = TestUtil.NextInt(Random(), 0, blockSize);
        o.WriteBytes(new byte[prefix]);

        long len = int.MaxValue + (long)TestUtil.NextInt(Random(), 1, 3 * blockSize);
        o.CopyBytes(@in, len);
        AssertEquals(len, bytesRead[0]);
        AssertEquals(prefix + len, o.Size());
    }

    private sealed class AnonymousDataInput(long[] bytesRead) : DataInput
    {
        public override byte ReadByte()
        {
            bytesRead[0]++;
            return 0;
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            bytesRead[0] += len;
        }

        public override void SkipBytes(long numBytes)
        {
            throw new NotSupportedException();
        }
    }

    public void TestToBufferListReturnsReadOnlyBuffers()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        dst.WriteBytes(new byte[100]);
        foreach (Special.ByteBuffer bb in dst.ToBufferList())
        {
            AssertTrue(bb.IsReadOnly);
        }
    }

    public void TestToWritableBufferListReturnsOriginalBuffers()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        foreach (Special.ByteBuffer bb in dst.ToWritableBufferList())
        {
            AssertTrue(!bb.IsReadOnly);
            // even the empty buffer should have a backing array.
            AssertTrue(bb.HasArray);
        }

        dst.WriteBytes(new byte[100]);
        foreach (Special.ByteBuffer bb in dst.ToWritableBufferList())
        {
            AssertTrue(!bb.IsReadOnly);
            // heap-based by default, so array should be there.
            AssertTrue(bb.HasArray);
        }
    }

    public void TestRamBytesUsed()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        // Empty output requires no RAM
        AssertEquals(0, @out.RamBytesUsed());
        // Non-empty buffer requires RAM
        @out.WriteInt(4);
        AssertEquals(@out.RamBytesUsed(), ComputeRamBytesUsed(@out));
        // Make sure this keeps working with multiple backing buffers
        while (@out.ToBufferList().Count < 2)
        {
            @out.WriteLong(42);
        }

        AssertEquals(@out.RamBytesUsed(), ComputeRamBytesUsed(@out));
        // Make sure this keeps working when increasing the block size
        int currentBlockCapacity = @out.ToBufferList()[0].Capacity;
        do
        {
            @out.WriteLong(42);
        }
        while (@out.ToBufferList()[0].Capacity == currentBlockCapacity);
        AssertEquals(@out.RamBytesUsed(), ComputeRamBytesUsed(@out));
        // Back to zero after a clear
        @out.Reset();
        AssertEquals(0, @out.RamBytesUsed());
        // And back to non-empty
        @out.WriteInt(4);
        AssertEquals(@out.RamBytesUsed(), ComputeRamBytesUsed(@out));
    }

    private static long ComputeRamBytesUsed(ByteBuffersDataOutput @out)
    {
        if (@out.Size() == 0)
        {
            return 0;
        }

        IList<Special.ByteBuffer> buffers = @out.ToBufferList();
        return buffers.Stream().MapToLong(v => v.Capacity).Sum() + buffers.Count * RamUsageEstimator.NUM_BYTES_OBJECT_REF;
    }
}
