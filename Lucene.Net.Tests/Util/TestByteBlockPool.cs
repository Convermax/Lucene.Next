using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestByteBlockPool : LuceneTestCase
{
    public virtual void TestAppendFromOtherPool()
    {
        Random random = Random();
        ByteBlockPool pool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        int numBytes = AtLeast(2 << 16);
        byte[] bytes = RandomBytes.RandomBytesOfLength(random, numBytes);
        pool.Append(bytes);
        ByteBlockPool anotherPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        byte[] existingBytes = new byte[AtLeast(500)];
        anotherPool.Append(existingBytes);
        // now slice and append to another pool
        int offset = TestUtil.NextInt(random, 1, 2 << 15);
        int length = bytes.Length - offset;
        if (random.NextBoolean())
        {
            length = TestUtil.NextInt(random, 1, length);
        }

        anotherPool.Append(pool, offset, length);
        AssertEquals(existingBytes.Length + length, anotherPool.GetPosition());
        byte[] results = new byte[length];
        anotherPool.ReadBytes(existingBytes.Length, results, 0, results.Length);
        for (int i = 0; i < length; i++)
        {
            AssertEquals("byte @ index=" + i, bytes[offset + i], results[i]);
        }
    }

    public virtual void TestReadAndWrite()
    {
        Counter bytesUsed = Counter.NewCounter();
        ByteBlockPool pool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        pool.NextBuffer();
        bool reuseFirst = Random().NextBoolean();
        for (int j = 0; j < 2; j++)
        {
            IList<BytesRef> list = new List<BytesRef>();
            int maxLength = AtLeast(500);
            int numValues = AtLeast(100);
            BytesRefBuilder @ref = new BytesRefBuilder();
            for (int i = 0; i < numValues; i++)
            {
                string value = TestUtil.RandomRealisticUnicodeString(Random(), maxLength);
                list.Add(new BytesRef(value));
                @ref.CopyChars(CharBuffer.Wrap(value));
                pool.Append(@ref.Get());
            }

            // verify
            long position = 0;
            BytesRefBuilder builder = new BytesRefBuilder();
            foreach (BytesRef expected in list)
            {
                @ref.Grow(expected.length);
                @ref.SetLength(expected.length);
                switch (Random().NextInt(2))
                {
                    case 0:
                        // copy bytes
                        pool.ReadBytes(position, @ref.Bytes(), 0, @ref.Length());
                        break;
                    case 1:
                        BytesRef scratch = new BytesRef();
                        pool.SetBytesRef(builder, scratch, position, @ref.Length());
                        Array.Copy(scratch.bytes, scratch.offset, @ref.Bytes(), 0, @ref.Length());
                        break;
                    default:
                        Fail();
                        break;
                }

                AssertEquals(expected, @ref.Get());
                position += @ref.Length();
            }

            pool.Reset(Random().NextBoolean(), reuseFirst);
            if (reuseFirst)
            {
                AssertEquals(ByteBlockPool.BYTE_BLOCK_SIZE, bytesUsed.Get());
            }
            else
            {
                AssertEquals(0, bytesUsed.Get());
                // prepare for next iter
                pool.NextBuffer();
            }
        }
    }

    public virtual void TestLargeRandomBlocks()
    {
        Counter bytesUsed = Counter.NewCounter();
        ByteBlockPool pool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        pool.NextBuffer();
        long totalBytes = 0;
        IList<byte[]> items = new List<byte[]>();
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

            byte[] bytes = new byte[size];
            Random().NextBytes(bytes);
            items.Add(bytes);
            pool.Append(new BytesRef(bytes));
            totalBytes += size;
            // make sure we report the correct position
            AssertEquals(totalBytes, pool.GetPosition());
        }

        long position = 0;
        foreach (byte[] expected in items)
        {
            byte[] actual = new byte[expected.Length];
            pool.ReadBytes(position, actual, 0, actual.Length);
            AssertTrue(DummyArrays.Equals(expected, actual));
            position += expected.Length;
        }
    }

    public virtual void TestTooManyAllocs()
    {
        // Use a mock allocator that doesn't waste memory
        ByteBlockPool pool = new ByteBlockPool(new AnonymousLuceneUtilIntBlockPoolAllocator(0));
        pool.NextBuffer();
        bool throwsException = false;
        for (int i = 0; i < int.MaxValue / ByteBlockPool.BYTE_BLOCK_SIZE + 1; i++)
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
        AssertTrue(pool.byteOffset + ByteBlockPool.BYTE_BLOCK_SIZE < pool.byteOffset);
    }

    private sealed class AnonymousLuceneUtilIntBlockPoolAllocator : ByteBlockPool.Allocator
    {
        internal readonly byte[] buffer = new byte[0];

        public AnonymousOrgApacheLuceneUtilIntBlockPoolAllocator(int blockSize) : base(blockSize)
        {
        }

        public override void RecycleByteBlocks(byte[][] blocks, int start, int end)
        {
        }

        public override byte[] GetByteBlock()
        {
            return buffer;
        }
    }
}