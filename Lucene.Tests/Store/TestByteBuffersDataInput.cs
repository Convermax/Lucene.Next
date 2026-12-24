using Lucene.Tests.Util;
using Lucene.Util;
using static J2N.RandomBytes;

namespace Lucene.Store;

public sealed class TestByteBuffersDataInput : LuceneTestCase
{
    public void TestSanity()
    {
        ByteBuffersDataOutput @out = new ByteBuffersDataOutput();
        ByteBuffersDataInput o1 = @out.ToDataInput();
        AssertEquals(0, o1.Length());
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            o1.ReadByte();
        }));
        @out.WriteByte((byte)(1));
        ByteBuffersDataInput o2 = @out.ToDataInput();
        AssertEquals(1, o2.Length());
        AssertEquals(0, o2.Position());
        AssertEquals(0, o1.Length());
        AssertTrue(o2.RamBytesUsed() > 0);
        AssertEquals(1, o2.ReadByte());
        AssertEquals(1, o2.Position());
        AssertEquals(1, o2.ReadByte(0));
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            o2.ReadByte();
        }));
        AssertEquals(1, o2.Position());
    }

    public void TestRandomReads()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        int max = LuceneTestCase.TEST_NIGHTLY ? 1000000 : 100000;
        IList<IOConsumer<Lucene.Store.DataInput>> reply = TestByteBuffersDataOutput.AddRandomData(dst, NonAssertingRandom(Random()), max);
        ByteBuffersDataInput src = dst.ToDataInput();
        foreach (IOConsumer<Lucene.Store.DataInput> c in reply)
        {
            c(src);
        }

        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            src.ReadByte();
        }));
    }

    public void TestRandomReadsOnSlices()
    {
        for (int reps = RandomIntBetween(1, 20); --reps > 0;)
        {
            ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
            byte[] prefix = new byte[RandomIntBetween(0, 1024 * 8)];
            dst.WriteBytes(prefix);
            int max = AtLeast(5000);
            IList<IOConsumer<Lucene.Store.DataInput>> reply = TestByteBuffersDataOutput.AddRandomData(dst, NonAssertingRandom(Random()), max);
            byte[] suffix = new byte[RandomIntBetween(0, 1024 * 8)];
            dst.WriteBytes(suffix);
            ByteBuffersDataInput src = dst.ToDataInput().Slice(prefix.Length, dst.Size() - prefix.Length - suffix.Length);
            AssertEquals(0, src.Position());
            AssertEquals(dst.Size() - prefix.Length - suffix.Length, src.Length());
            foreach (IOConsumer<Lucene.Store.DataInput> c in reply)
            {
                c(src);
            }

            LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
            {
                src.ReadByte();
            }));
        }
    }

    public void TestSeekEmpty()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        ByteBuffersDataInput @in = dst.ToDataInput();
        @in.Seek(0);
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            @in.Seek(1);
        }));
        @in.Seek(0);
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            @in.ReadByte();
        }));
    }

    public void TestSeekAndSkip()
    {
        for (int reps = RandomIntBetween(1, 200); --reps > 0;)
        {
            ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
            byte[] prefix = new byte[]
            {
            };
            if (RandomBoolean())
            {
                prefix = new byte[RandomIntBetween(1, 1024 * 8)];
                dst.WriteBytes(prefix);
            }

            int max = 1000;
            IList<IOConsumer<Lucene.Store.DataInput>> reply = TestByteBuffersDataOutput.AddRandomData(dst, Random(), max);
            ByteBuffersDataInput @in = dst.ToDataInput().Slice(prefix.Length, dst.Size() - prefix.Length);
            @in.Seek(0);
            foreach (IOConsumer<Lucene.Store.DataInput> c in reply)
            {
                c(@in);
            }

            @in.Seek(0);
            foreach (IOConsumer<Lucene.Store.DataInput> c in reply)
            {
                c(@in);
            }

            byte[] array = dst.ToArrayCopy();
            array = ArrayUtil.CopyOfSubArray(array, prefix.Length, array.Length);
            // test seeking
            for (int i = 0; i < 1000; i++)
            {
                int offs = RandomIntBetween(0, array.Length - 1);
                @in.Seek(offs);
                AssertEquals(offs, @in.Position());
                AssertEquals(array[offs], @in.ReadByte());
            }

            // test skipping
            int maxSkipTo = array.Length - 1;
            @in.Seek(0);
            // skip chunks of bytes until exhausted
            for (int curr = 0; curr < maxSkipTo;)
            {
                int skipTo = RandomIntBetween(curr, maxSkipTo);
                int step = skipTo - curr;
                @in.SkipBytes(step);
                AssertEquals(array[skipTo], @in.ReadByte());
                // +1 for read byte
                curr = skipTo + 1;
            }

            @in.Seek(@in.Length());
            AssertEquals(@in.Length(), @in.Position());
            LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
            {
                @in.ReadByte();
            }));
        }
    }

    public void TestSlicingWindow()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        AssertEquals(0, dst.ToDataInput().Slice(0, 0).Length());
        dst.WriteBytes(RandomBytesOfLength(Random(), 1024 * 8));
        ByteBuffersDataInput @in = dst.ToDataInput();
        for (int offset = 0, max = (int)(dst.Size()); offset < max; offset++)
        {
            AssertEquals(0, @in.Slice(offset, 0).Length());
            AssertEquals(1, @in.Slice(offset, 1).Length());
            int window = Math.Min(max - offset, 1024);
            AssertEquals(window, @in.Slice(offset, window).Length());
        }

        AssertEquals(0, @in.Slice((int)(dst.Size()), 0).Length());
    }

    //[Timeout(millis: 5000)]
    public void TestEofOnArrayReadPastBufferSize()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        dst.WriteBytes(new byte[10]);
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            ByteBuffersDataInput @in = dst.ToDataInput();
            @in.ReadBytes(new byte[100], 0, 100);
        }));
        LuceneTestCase.ExpectThrows<System.IO.EndOfStreamException>(typeof(System.IO.EndOfStreamException), (() =>
        {
            ByteBuffersDataInput @in = dst.ToDataInput();
            @in.ReadBytes(Special.ByteBuffer.Allocate(100), 100);
        }));
    }

    public void TestEofOnRandomAccessReadPastBufferSize()
    {
        ByteBuffersDataOutput dst = new ByteBuffersDataOutput();
        byte[] data = new byte[10];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = (byte)i;
        }

        dst.WriteBytes(data);

        // Assert that we know throw EOFException
        LuceneTestCase.ExpectThrows(typeof(System.IO.EndOfStreamException), () => dst.ToDataInput().ReadBytes(5L, new byte[100], 0, 100));

        // A valid random-access read that ends exactly at the last (partial) block's limit must still
        // succeed and return the right bytes.
        ByteBuffersDataInput @in = dst.ToDataInput();
        byte[] tail = new byte[5];
        @in.ReadBytes(5L, tail, 0, 5);
        AssertArrayEquals(new byte[] { 5, 6, 7, 8, 9 }, tail);
    }

    // https://issues.apache.org/jira/browse/LUCENE-8625
    public void TestSlicingLargeBuffers()
    {
        // Simulate a "large" (> 4GB) input by duplicating
        // buffers with the same content.
        int MB = 1024 * 1024;
        byte[] pageBytes = RandomBytesOfLength(Random(), 4 * MB);
        Special.ByteBuffer page = Special.ByteBuffer.Wrap(pageBytes);
        // Add some head shift on the first buffer.
        int shift = RandomIntBetween(0, pageBytes.Length / 2);
        long simulatedLength = RandomLongBetween(0, 2018) + 4L * int.MaxValue;
        IList<Special.ByteBuffer> buffers = new List<Special.ByteBuffer>();
        long remaining = simulatedLength + shift;
        while (remaining > 0)
        {
            Special.ByteBuffer bb = page.Duplicate();
            if (bb.Remaining > remaining)
            {
                bb.Limit = (checked((int)(bb.Position + remaining)));
            }

            buffers.Add(bb);
            remaining -= bb.Remaining;
        }

        buffers[0].Position = (shift);
        ByteBuffersDataInput dst = new ByteBuffersDataInput(buffers);
        AssertEquals(simulatedLength, dst.Length());
        long max = dst.Length();
        long offset = 0;
        for (; offset < max; offset += RandomIntBetween(MB, 4 * MB))
        {
            AssertEquals(0, dst.Slice(offset, 0).Length());
            AssertEquals(1, dst.Slice(offset, 1).Length());
            long window = Math.Min(max - offset, 1024);
            ByteBuffersDataInput slice = dst.Slice(offset, window);
            AssertEquals(window, slice.Length());
            // Sanity check of the content against original pages.
            for (int i = 0; i < window; i++)
            {
                byte expected = pageBytes[(int)(((shift + offset + i) % pageBytes.Length))];
                AssertEquals(expected, slice.ReadByte(i));
            }
        }
    }
}
