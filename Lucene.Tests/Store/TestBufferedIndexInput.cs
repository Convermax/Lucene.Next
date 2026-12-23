using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Store;
public class TestBufferedIndexInput : LuceneTestCase
{
    private static readonly long TEST_FILE_LENGTH = 100 * 1024;
    // Call readByte() repeatedly, past the buffer boundary, and see that it
    // is working as expected.
    // Our input comes from a dynamically generated/ "file" - see
    // MyBufferedIndexInput below.
    public virtual void TestReadByte()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput();
        for (int i = 0; i < BufferedIndexInput.BUFFER_SIZE * 10; i++)
        {
            AssertEquals(input.ReadByte(), Byten(i));
        }
    }

    // Call readBytes() repeatedly, with various chunk sizes (from 1 byte to
    // larger than the buffer size), and see that it returns the bytes we expect.
    // Our input comes from a dynamically generated "file" -
    // see MyBufferedIndexInput below.
    public virtual void TestReadBytes()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput();
        RunReadBytes(input, BufferedIndexInput.BUFFER_SIZE, Random());
    }

    private void RunReadBytes(IndexInput input, int bufferSize, Random r)
    {
        int pos = 0;
        // gradually increasing size:
        for (int size = 1; size < bufferSize * 10; size = size + size / 200 + 1)
        {
            CheckReadBytes(input, size, pos);
            pos += size;
            if (pos >= TEST_FILE_LENGTH)
            {
                // wrap
                pos = 0;
                input.Seek(0L);
            }
        }

        // wildly fluctuating size:
        for (long i = 0; i < 100; i++)
        {
            int size = r.NextInt(10000);
            CheckReadBytes(input, 1 + size, pos);
            pos += 1 + size;
            if (pos >= TEST_FILE_LENGTH)
            {
                // wrap
                pos = 0;
                input.Seek(0L);
            }
        }

        // constant small size (7 bytes):
        for (int i = 0; i < bufferSize; i++)
        {
            CheckReadBytes(input, 7, pos);
            pos += 7;
            if (pos >= TEST_FILE_LENGTH)
            {
                // wrap
                pos = 0;
                input.Seek(0L);
            }
        }
    }

    private byte[] buffer = new byte[10];
    private void CheckReadBytes(IndexInput input, int size, int pos)
    {
        // Just to see that "offset" is treated properly in readBytes(), we
        // add an arbitrary offset at the beginning of the array
        // arbitrary
        int offset = size % 10;
        buffer = ArrayUtil.Grow(buffer, offset + size);
        AssertEquals(pos, input.GetFilePointer());
        long left = TEST_FILE_LENGTH - input.GetFilePointer();
        if (left <= 0)
        {
            return;
        }
        else if (left < size)
        {
            size = (int)(left);
        }

        input.ReadBytes(buffer, offset, size);
        AssertEquals(pos + size, input.GetFilePointer());
        for (int i = 0; i < size; i++)
        {
            AssertEquals("pos=" + i + " filepos=" + (pos + i), Byten(pos + i), buffer[offset + i]);
        }
    }

    // This tests that attempts to readBytes() past an EOF will fail, while
    // reads up to the EOF will succeed. The EOF is determined by the
    // BufferedIndexInput's arbitrary length() value.
    public virtual void TestEOF()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput(1024);
        // see that we can read all the bytes at one go:
        CheckReadBytes(input, (int)(input.Length()), 0);
        // go back and see that we can't read more than that, for small and
        // large overflows:
        int pos = (int)(input.Length()) - 10;
        input.Seek(pos);
        CheckReadBytes(input, 10, pos);
        input.Seek(pos);
        // block read past end of file
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            CheckReadBytes(input, 11, pos);
        }));
        input.Seek(pos);
        // block read past end of file
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            CheckReadBytes(input, 50, pos);
        }));
        input.Seek(pos);
        // block read past end of file
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            CheckReadBytes(input, 100000, pos);
        }));
    }

    // Test that when reading backwards, we page backwards rather than refilling
    // on every call
    public virtual void TestBackwardsByteReads()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput(BufferedIndexInput.BUFFER_SIZE * 8);
        for (int i = 2 * BufferedIndexInput.BUFFER_SIZE; i > 0; i -= Random().NextInt(16))
        {
            AssertEquals(Byten(i), input.ReadByte(i));
        }

        AssertEquals(3, input.readCount);
    }

    public virtual void TestBackwardsShortReads()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput(BufferedIndexInput.BUFFER_SIZE * 8);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(2);
        bb.Order(ByteOrder.LittleEndian);
        for (int i = 2 * BufferedIndexInput.BUFFER_SIZE; i > 0; i -= (Random().NextInt(16) + 1))
        {
            bb.Clear();
            bb.Put(Byten(i));
            bb.Put(Byten(i + 1));
            AssertEquals(bb.GetShort(0), input.ReadShort(i));
        }

        // readCount can be three or four, depending on whether or not we had to adjust the bufferStart
        // to include a whole short
        AssertTrue("Expected 4 or 3, got " + input.readCount, input.readCount == 4 || input.readCount == 3);
    }

    public virtual void TestBackwardsIntReads()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput(BufferedIndexInput.BUFFER_SIZE * 8);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(4);
        bb.Order(ByteOrder.LittleEndian);
        for (int i = 2 * BufferedIndexInput.BUFFER_SIZE; i > 0; i -= (Random().NextInt(16) + 3))
        {
            bb.Clear();
            bb.Put(Byten(i));
            bb.Put(Byten(i + 1));
            bb.Put(Byten(i + 2));
            bb.Put(Byten(i + 3));
            AssertEquals(bb.GetInt(0), input.ReadInt(i));
        }

        // readCount can be three or four, depending on whether or not we had to adjust the bufferStart
        // to include a whole int
        AssertTrue("Expected 4 or 3, got " + input.readCount, input.readCount == 4 || input.readCount == 3);
    }

    public virtual void TestBackwardsLongReads()
    {
        MyBufferedIndexInput input = new MyBufferedIndexInput(BufferedIndexInput.BUFFER_SIZE * 8);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(8);
        bb.Order(ByteOrder.LittleEndian);
        for (int i = 2 * BufferedIndexInput.BUFFER_SIZE; i > 0; i -= (Random().NextInt(16) + 7))
        {
            bb.Clear();
            bb.Put(Byten(i));
            bb.Put(Byten(i + 1));
            bb.Put(Byten(i + 2));
            bb.Put(Byten(i + 3));
            bb.Put(Byten(i + 4));
            bb.Put(Byten(i + 5));
            bb.Put(Byten(i + 6));
            bb.Put(Byten(i + 7));
            AssertEquals(bb.GetLong(0), input.ReadLong(i));
        }

        // readCount can be three or four, depending on whether or not we had to adjust the bufferStart
        // to include a whole long
        AssertTrue("Expected 4 or 3, got " + input.readCount, input.readCount == 4 || input.readCount == 3);
    }

    public virtual void TestReadFloats()
    {
        int length = 1024 * 8;
        MyBufferedIndexInput input = new MyBufferedIndexInput(length);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(sizeof(float)).Order(ByteOrder.LittleEndian);
        int bufferLength = 128;
        float[] floatBuffer = new float[bufferLength];
        for (int alignment = 0; alignment < sizeof(float); alignment++)
        {
            input.Seek(0);
            for (int i = 0; i < alignment; i++)
            {
                input.ReadByte();
            }

            int bulkReads = length / (bufferLength * sizeof(float)) - 1;
            for (int i = 0; i < bulkReads; i++)
            {
                int pos = alignment + i * bufferLength * sizeof(float);
                int floatOffset = Random().NextInt(3);
                input.SkipBytes(floatOffset * sizeof(float));
                input.ReadFloats(floatBuffer, floatOffset, bufferLength - floatOffset);
                for (int idx = floatOffset; idx < bufferLength; idx++)
                {
                    int offset = pos + idx * sizeof(float);
                    bb.Position = (0);bb.Put(Byten(offset)).Put(Byten(offset + 1)).Put(Byten(offset + 2)).Put(Byten(offset + 3));
                    AssertEquals(FloatUtils.FloatToRawIntBits(bb.GetFloat(0)), FloatUtils.FloatToRawIntBits(floatBuffer[idx]));
                }
            }
        }
    }

    public virtual void TestReadInts()
    {
        int length = 1024 * 8;
        MyBufferedIndexInput input = new MyBufferedIndexInput(length);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(sizeof(int)).Order(ByteOrder.LittleEndian);
        int bufferLength = 128;
        int[] intBuffer = new int[bufferLength];
        for (int alignment = 0; alignment < sizeof(int); alignment++)
        {
            input.Seek(0);
            for (int i = 0; i < alignment; i++)
            {
                input.ReadByte();
            }

            int bulkReads = length / (bufferLength * sizeof(int)) - 1;
            for (int i = 0; i < bulkReads; i++)
            {
                int pos = alignment + i * bufferLength * sizeof(int);
                int intOffset = Random().NextInt(3);
                input.SkipBytes(intOffset * sizeof(int));
                input.ReadInts(intBuffer, intOffset, bufferLength - intOffset);
                for (int idx = intOffset; idx < bufferLength; idx++)
                {
                    int offset = pos + idx * sizeof(int);
                    bb.Position = (0);bb.Put(Byten(offset)).Put(Byten(offset + 1)).Put(Byten(offset + 2)).Put(Byten(offset + 3));
                    AssertEquals(bb.GetInt(0), intBuffer[idx]);
                }
            }
        }
    }

    public virtual void TestReadLongs()
    {
        int length = 1024 * 8;
        MyBufferedIndexInput input = new MyBufferedIndexInput(length);
        Special.ByteBuffer bb = Special.ByteBuffer.Allocate(sizeof(long) ).Order(ByteOrder.LittleEndian);
        int bufferLength = 128;
        long[] longBuffer = new long[bufferLength];
        for (int alignment = 0; alignment < sizeof(long) ; alignment++)
        {
            input.Seek(0);
            for (int i = 0; i < alignment; i++)
            {
                input.ReadByte();
            }

            int bulkReads = length / (bufferLength * sizeof(long) ) - 1;
            for (int i = 0; i < bulkReads; i++)
            {
                int pos = alignment + i * bufferLength * sizeof(long) ;
                int longOffset = Random().NextInt(3);
                input.SkipBytes(longOffset * sizeof(long) );
                input.ReadLongs(longBuffer, longOffset, bufferLength - longOffset);
                for (int idx = longOffset; idx < bufferLength; idx++)
                {
                    int offset = pos + idx * sizeof(long) ;
                    bb.Position = (0);bb.Put(Byten(offset)).Put(Byten(offset + 1)).Put(Byten(offset + 2)).Put(Byten(offset + 3)).Put(Byten(offset + 4)).Put(Byten(offset + 5)).Put(Byten(offset + 6)).Put(Byten(offset + 7));
                    AssertEquals(bb.GetLong(0), longBuffer[idx]);
                }
            }
        }
    }

    // byten emulates a file - byten(n) returns the n'th byte in that file.
    // MyBufferedIndexInput reads this "file".
    private static byte Byten(long n)
    {
        return (byte)((n * n % 256));
    }

    private class MyBufferedIndexInput : BufferedIndexInput
    {
        private long pos;
        private readonly long len;
        internal long readCount = 0;
        public MyBufferedIndexInput(long len) : base("MyBufferedIndexInput(len=" + len + ")", BufferedIndexInput.BUFFER_SIZE)
        {
            this.len = len;
            this.pos = 0;
        }

        public MyBufferedIndexInput() : this(long.MaxValue)
        {
        }

        protected override void ReadInternal(Special.ByteBuffer b)
        {
            readCount++;
            while (b.HasRemaining)
            {
                b.Put(Byten(pos++));
            }
        }

        protected override void SeekInternal(long pos)
        {
            this.pos = pos;
        }

        public override void Dispose()
        {
        }

        public override long Length()
        {
            return len;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            throw new NotSupportedException();
        }
    }
}