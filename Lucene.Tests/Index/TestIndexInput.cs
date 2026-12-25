using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexInput : LuceneTestCase
{
    internal static readonly byte[] ReadTestBytes = new byte[]
    {
        (byte)0x80,
        0x01,
        (byte)0xFF,
        0x7F,
        (byte)0x80,
        (byte)0x80,
        0x01,
        (byte)0x81,
        (byte)0x80,
        0x01,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0x07,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0x0F,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0x07,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0xFF,
        (byte)0x7F,
        0x06,
        (byte)'L',
        (byte)'u',
        (byte)'c',
        (byte)'e',
        (byte)'n',
        (byte)'e',
        0x02,
        (byte)0xC2,
        (byte)0xBF,
        0x0A,
        (byte)'L',
        (byte)'u',
        (byte)0xC2,
        (byte)0xBF,
        (byte)'c',
        (byte)'e',
        (byte)0xC2,
        (byte)0xBF,
        (byte)'n',
        (byte)'e',
        0x03,
        (byte)0xE2,
        (byte)0x98,
        (byte)0xA0,
        0x0C,
        (byte)'L',
        (byte)'u',
        (byte)0xE2,
        (byte)0x98,
        (byte)0xA0,
        (byte)'c',
        (byte)'e',
        (byte)0xE2,
        (byte)0x98,
        (byte)0xA0,
        (byte)'n',
        (byte)'e',
        0x04,
        (byte)0xF0,
        (byte)0x9D,
        (byte)0x84,
        (byte)0x9E,
        0x08,
        (byte)0xF0,
        (byte)0x9D,
        (byte)0x84,
        (byte)0x9E,
        (byte)0xF0,
        (byte)0x9D,
        (byte)0x85,
        (byte)0xA0,
        0x0E,
        (byte)'L',
        (byte)'u',
        (byte)0xF0,
        (byte)0x9D,
        (byte)0x84,
        (byte)0x9E,
        (byte)'c',
        (byte)'e',
        (byte)0xF0,
        (byte)0x9D,
        (byte)0x85,
        (byte)0xA0,
        (byte)'n',
        (byte)'e',
        0x01,
        0x00,
        0x08,
        (byte)'L',
        (byte)'u',
        0x00,
        (byte)'c',
        (byte)'e',
        0x00,
        (byte)'n',
        (byte)'e'
    };
    internal static readonly int Count = RandomMultiplier * 65536;
    internal static int[] Ints;
    internal static long[] Longs;
    internal static byte[] RandomTestBytes;
    public TestIndexInput()
    {
        Random random = Random();
        Ints = new int[Count];
        Longs = new long[Count];
        RandomTestBytes = new byte[Count * (5 + 4 + 9 + 8)];
        ByteArrayDataOutput bdo = new ByteArrayDataOutput(RandomTestBytes);
        for (int i = 0; i < Count; i++)
        {
            int i1 = Ints[i] = random.NextInt();
            bdo.WriteVInt(i1);
            bdo.WriteInt(i1);
            long l1;
            if (Rarely())
            {
                // a long with lots of zeroes at the end
                l1 = Longs[i] = TestUtil.NextLong(random, 0, int.MaxValue) << 32;
            }
            else
            {
                l1 = Longs[i] = TestUtil.NextLong(random, 0, long.MaxValue);
            }

            bdo.WriteVLong(l1);
            bdo.WriteLong(l1);
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        Ints = null;
        Longs = null;
        RandomTestBytes = null;
    }

    internal virtual void CheckReads(DataInput @is, Type expectedEx)
    {
        AssertEquals(128, @is.ReadVInt());
        AssertEquals(16383, @is.ReadVInt());
        AssertEquals(16384, @is.ReadVInt());
        AssertEquals(16385, @is.ReadVInt());
        AssertEquals(int.MaxValue, @is.ReadVInt());
        AssertEquals(-1, @is.ReadVInt());
        AssertEquals((long)int.MaxValue, @is.ReadVLong());
        AssertEquals(long.MaxValue, @is.ReadVLong());
        AssertEquals("Lucene", @is.ReadString());
        AssertEquals("¿", @is.ReadString());
        AssertEquals("Lu¿ce¿ne", @is.ReadString());
        AssertEquals("☠", @is.ReadString());
        AssertEquals("Lu☠ce☠ne", @is.ReadString());
        AssertEquals("𝄞", @is.ReadString());
        AssertEquals("𝄞𝅘𝅥𝅮", @is.ReadString());
        AssertEquals("Lu𝄞ce𝅘𝅥𝅮ne", @is.ReadString());
        AssertEquals("\0", @is.ReadString());
        AssertEquals("Lu\0ce\0ne", @is.ReadString());
    }

    internal virtual void CheckRandomReads(DataInput @is)
    {
        for (int i = 0; i < Count; i++)
        {
            AssertEquals(Ints[i], @is.ReadVInt());
            AssertEquals(Ints[i], @is.ReadInt());
            AssertEquals(Longs[i], @is.ReadVLong());
            AssertEquals(Longs[i], @is.ReadLong());
        }
    }

    internal virtual void CheckSeeksAndSkips(IndexInput @is, Random random)
    {
        long len = @is.Length();
        int iterations = LuceneTestCase.TestNightly ? 1000 : 10;
        for (int i = 0; i < iterations; i++)
        {
            // make sure we're at the start
            @is.Seek(0);
            for (long curr = 0; curr < len;)
            {
                long maxSkipTo = len - 1;
                // if we're close to the end, just skip all the way
                long skipTo = (len - curr < 10) ? maxSkipTo : TestUtil.NextLong(random, curr, maxSkipTo);
                long skipDelta = skipTo - curr;
                // first reposition using seek
                byte startByte1 = @is.ReadByte();
                @is.Seek(skipTo);
                byte endByte1 = @is.ReadByte();
                // do the same thing but with skipBytes
                @is.Seek(curr);
                byte startByte2 = @is.ReadByte();
                @is.Seek(curr);
                @is.SkipBytes(skipDelta);
                byte endByte2 = @is.ReadByte();
                AssertEquals(startByte1, startByte2);
                AssertEquals(endByte1, endByte2);
                // +1 since we read the byte we seek/skip to
                AssertEquals(curr + skipDelta + 1, @is.GetFilePointer());
                curr = @is.GetFilePointer();
            }
        }
    }

    // this test checks the IndexInput methods of any impl
    public virtual void TestRawIndexInputRead()
    {
        for (int i = 0; i < 10; i++)
        {
            Random random = Random();
            Directory dir = NewDirectory();
            IndexOutput os = dir.CreateOutput("foo", NewIOContext(random));
            os.WriteBytes(ReadTestBytes, ReadTestBytes.Length);
            os.Dispose();
            IndexInput @is = dir.OpenInput("foo", NewIOContext(random));
            CheckReads(@is, typeof(IOException));
            CheckSeeksAndSkips(@is, random);
            @is.Dispose();
            os = dir.CreateOutput("bar", NewIOContext(random));
            os.WriteBytes(RandomTestBytes, RandomTestBytes.Length);
            os.Dispose();
            @is = dir.OpenInput("bar", NewIOContext(random));
            CheckRandomReads(@is);
            CheckSeeksAndSkips(@is, random);
            @is.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestByteArrayDataInput()
    {
        ByteArrayDataInput @is = new ByteArrayDataInput(ReadTestBytes);
        CheckReads(@is, typeof(Exception));
        @is = new ByteArrayDataInput(RandomTestBytes);
        CheckRandomReads(@is);
    }

    public virtual void TestNoReadOnSkipBytes()
    {
        long len = LuceneTestCase.TestNightly ? long.MaxValue : 1000000;
        long maxSeekPos = len - 1;
        IndexInput @is = GetIndexInput(len);
        while (@is.GetFilePointer() < maxSeekPos)
        {
            long seekPos = TestUtil.NextLong(Random(), @is.GetFilePointer(), maxSeekPos);
            long skipDelta = seekPos - @is.GetFilePointer();
            @is.SkipBytes(skipDelta);
            AssertEquals(seekPos, @is.GetFilePointer());
        }
    }

    public virtual IndexInput GetIndexInput(long len)
    {
        return new InterceptingIndexInput("foo", len);
    }

    /// <summary>
    /// Mock IndexInput that just tracks a position (which responds to seek/skip) and throws if
    /// #readByte or #readBytes are called, ensuring seek/skip doesn't invoke reads.
    /// </summary>
    protected sealed class InterceptingIndexInput : IndexInput
    {
        internal long pos = 0;
        internal readonly long len;
        public InterceptingIndexInput(string resourceDescription, long len) : base(resourceDescription)
        {
            this.len = len;
        }

        public override void Seek(long pos)
        {
            this.pos = pos;
        }

        public override long GetFilePointer()
        {
            return pos;
        }

        public override long Length()
        {
            return len;
        }

        public override byte ReadByte()
        {
            throw new NotSupportedException();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            throw new NotSupportedException();
        }

        public override void Dispose()
        {
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            throw new NotSupportedException();
        }
    }
}
