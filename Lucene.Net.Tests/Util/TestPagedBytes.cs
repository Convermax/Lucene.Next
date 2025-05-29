using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
public class TestPagedBytes : LuceneTestCase
{
    // Writes random byte/s to "normal" file in dir, then
    // copies into PagedBytes and verifies with
    // PagedBytes.Reader:
    public virtual void TestDataInputOutput()
    {
        Random random = Random();
        int numIters = AtLeast(1);
        for (int iter = 0; iter < numIters; iter++)
        {
            BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("testOverflow"));
            if (dir is MockDirectoryWrapper)
            {
                ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
            }

            int blockBits = TestUtil.NextInt(random, 1, 20);
            int blockSize = 1 << blockBits;
            PagedBytes p = new PagedBytes(blockBits);
            Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
            int numBytes;
            if (TEST_NIGHTLY)
            {
                numBytes = TestUtil.NextInt(Random(), 2, 10000000);
            }
            else
            {
                numBytes = TestUtil.NextInt(Random(), 2, 1000000);
            }

            byte[] answer = new byte[numBytes];
            random.NextBytes(answer);
            int written = 0;
            while (written < numBytes)
            {
                if (random.NextInt(100) == 7)
                {
                    @out.WriteByte(answer[written++]);
                }
                else
                {
                    int chunk = Math.Min(random.NextInt(1000), numBytes - written);
                    @out.WriteBytes(answer, written, chunk);
                    written += chunk;
                }
            }

            @out.Dispose();
            IndexInput input = dir.OpenInput("foo", IOContext.DEFAULT);
            Org.Apache.Lucene.Store.DataInput @in = input.Clone();
            p.Copy(input, input.Length());
            PagedBytes.Reader reader = p.Freeze(random.NextBoolean());
            byte[] verify = new byte[numBytes];
            int read = 0;
            while (read < numBytes)
            {
                if (random.NextInt(100) == 7)
                {
                    verify[read++] = @in.ReadByte();
                }
                else
                {
                    int chunk = Math.Min(random.NextInt(1000), numBytes - read);
                    @in.ReadBytes(verify, read, chunk);
                    read += chunk;
                }
            }

            AssertTrue(Arrays.Equals(answer, verify));
            BytesRef slice = new BytesRef();
            for (int iter2 = 0; iter2 < 100; iter2++)
            {
                int pos = random.NextInt(numBytes - 1);
                AssertEquals(answer[pos], reader.GetByte(pos));
                int len = random.NextInt(Math.Min(blockSize + 1, numBytes - pos));
                reader.FillSlice(slice, pos, len);
                for (int byteUpto = 0; byteUpto < len; byteUpto++)
                {
                    AssertEquals(answer[pos + byteUpto], slice.bytes[slice.offset + byteUpto]);
                }
            }

            input.Dispose();
            dir.Dispose();
        }
    }

    // Writes random byte/s into PagedBytes via
    // .getDataOutput(), then verifies with
    // PagedBytes.getDataInput():
    public virtual void TestDataInputOutput2()
    {
        Random random = Random();
        int numIters = AtLeast(1);
        for (int iter = 0; iter < numIters; iter++)
        {
            int blockBits = TestUtil.NextInt(random, 1, 20);
            int blockSize = 1 << blockBits;
            PagedBytes p = new PagedBytes(blockBits);
            Org.Apache.Lucene.Store.DataOutput @out = p.GetDataOutput();
            int numBytes;
            if (TEST_NIGHTLY)
            {
                numBytes = TestUtil.NextInt(Random(), 1, 10000000);
            }
            else
            {
                numBytes = TestUtil.NextInt(Random(), 1, 1000000);
            }

            byte[] answer = new byte[numBytes];
            Random().NextBytes(answer);
            int written = 0;
            while (written < numBytes)
            {
                if (Random().NextInt(10) == 7)
                {
                    @out.WriteByte(answer[written++]);
                }
                else
                {
                    int chunk = Math.Min(Random().NextInt(1000), numBytes - written);
                    @out.WriteBytes(answer, written, chunk);
                    written += chunk;
                }
            }

            PagedBytes.Reader reader = p.Freeze(random.NextBoolean());
            Org.Apache.Lucene.Store.DataInput @in = p.GetDataInput();
            byte[] verify = new byte[numBytes];
            int read = 0;
            while (read < numBytes)
            {
                if (Random().NextInt(10) == 7)
                {
                    verify[read++] = @in.ReadByte();
                }
                else
                {
                    int chunk = Math.Min(Random().NextInt(1000), numBytes - read);
                    @in.ReadBytes(verify, read, chunk);
                    read += chunk;
                }
            }

            AssertTrue(Arrays.Equals(answer, verify));
            BytesRef slice = new BytesRef();
            for (int iter2 = 0; iter2 < 100; iter2++)
            {
                int pos = random.NextInt(numBytes - 1);
                int len = random.NextInt(Math.Min(blockSize + 1, numBytes - pos));
                reader.FillSlice(slice, pos, len);
                for (int byteUpto = 0; byteUpto < len; byteUpto++)
                {
                    AssertEquals(answer[pos + byteUpto], slice.bytes[slice.offset + byteUpto]);
                }
            }

            // test skipping
            Org.Apache.Lucene.Store.DataInput in2 = p.GetDataInput();
            int maxSkipTo = numBytes - 1;
            // skip chunks of bytes until exhausted
            for (int curr = 0; curr < maxSkipTo;)
            {
                int skipTo = TestUtil.NextInt(random, curr, maxSkipTo);
                int step = skipTo - curr;
                in2.SkipBytes(step);
                AssertEquals(answer[skipTo], in2.ReadByte());
                // +1 for read byte
                curr = skipTo + 1;
            }
        }
    }

    public virtual void TestOverflow()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("testOverflow"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        int blockBits = TestUtil.NextInt(Random(), 14, 28);
        int blockSize = 1 << blockBits;
        byte[] arr = new byte[TestUtil.NextInt(Random(), blockSize / 2, blockSize * 2)];
        for (int i = 0; i < arr.Length; ++i)
        {
            arr[i] = (byte)(i);
        }

        long numBytes = (1L << 31) + TestUtil.NextInt(Random(), 1, blockSize * 3);
        PagedBytes p = new PagedBytes(blockBits);
        Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("foo", IOContext.DEFAULT);
        for (long i = 0; i < numBytes;)
        {
            AssertEquals(i, @out.GetFilePointer());
            int len = (int)(Math.Min(arr.Length, numBytes - i));
            @out.WriteBytes(arr, len);
            i += len;
        }

        AssertEquals(numBytes, @out.GetFilePointer());
        @out.Dispose();
        IndexInput @in = dir.OpenInput("foo", IOContext.DEFAULT);
        p.Copy(@in, numBytes);
        PagedBytes.Reader reader = p.Freeze(Random().NextBoolean());
        foreach (long offset in new long[]
        {
            0L,
            int.MaxValue,
            numBytes - 1,
            TestUtil.NextLong(Random(), 1, numBytes - 2)
        }

        )
        {
            BytesRef b = new BytesRef();
            reader.FillSlice(b, offset, 1);
            AssertEquals(arr[(int)((offset % arr.Length))], b.bytes[b.offset]);
        }

        @in.Dispose();
        dir.Dispose();
    }

    public virtual void TestRamBytesUsed()
    {
        int blockBits = TestUtil.NextInt(Random(), 4, 22);
        PagedBytes b = new PagedBytes(blockBits);
        int totalBytes = Random().NextInt(10000);
        for (long pointer = 0; pointer < totalBytes;)
        {
            BytesRef bytes = NewBytesRef(TestUtil.RandomSimpleString(Random(), 10));
            pointer = b.CopyUsingLengthPrefix(bytes);
        }

        AssertEquals(RamUsageTester.RamUsed(b), b.RamBytesUsed());
        PagedBytes.Reader reader = b.Freeze(Random().NextBoolean());
        AssertEquals(RamUsageTester.RamUsed(b), b.RamBytesUsed());
        AssertEquals(RamUsageTester.RamUsed(reader), reader.RamBytesUsed());
    }
}