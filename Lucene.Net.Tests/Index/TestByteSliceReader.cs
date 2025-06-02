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

namespace Lucene.Index;
public class TestByteSliceReader : LuceneTestCase
{
    private static byte[] RANDOM_DATA;
    private static ByteBlockPool BLOCK_POOL;
    private static int BLOCK_POOL_END;
    [BeforeClass]
    public static void BeforeClass()
    {
        int len = AtLeast(100);
        RANDOM_DATA = new byte[len];
        Random().NextBytes(RANDOM_DATA);
        BLOCK_POOL = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        BLOCK_POOL.NextBuffer();
        ByteSlicePool slicePool = new ByteSlicePool(BLOCK_POOL);
        byte[] buffer = BLOCK_POOL.buffer;
        int upto = slicePool.NewSlice(ByteSlicePool.FIRST_LEVEL_SIZE);
        foreach (byte randomByte in RANDOM_DATA)
        {
            if ((buffer[upto] & 16) != 0)
            {
                upto = slicePool.AllocSlice(buffer, upto);
                buffer = BLOCK_POOL.buffer;
            }

            buffer[upto++] = randomByte;
        }

        BLOCK_POOL_END = upto;
    }

    [AfterClass]
    public static void AfterClass()
    {
        RANDOM_DATA = null;
        BLOCK_POOL = null;
    }

    public virtual void TestReadByte()
    {
        ByteSliceReader sliceReader = new ByteSliceReader();
        sliceReader.Init(BLOCK_POOL, 0, BLOCK_POOL_END);
        foreach (byte expected in RANDOM_DATA)
        {
            AssertEquals(expected, sliceReader.ReadByte());
        }
    }

    public virtual void TestSkipBytes()
    {
        Random random = Random();
        ByteSliceReader sliceReader = new ByteSliceReader();
        int maxSkipTo = RANDOM_DATA.Length - 1;
        int iterations = AtLeast(random, 10);
        for (int i = 0; i < iterations; i++)
        {
            sliceReader.Init(BLOCK_POOL, 0, BLOCK_POOL_END);
            // skip random chunks of bytes until exhausted
            for (int curr = 0; curr < maxSkipTo;)
            {
                int skipTo = TestUtil.NextInt(random, curr, maxSkipTo);
                int step = skipTo - curr;
                sliceReader.SkipBytes(step);
                AssertEquals(RANDOM_DATA[skipTo], sliceReader.ReadByte());
                // +1 for read byte
                curr = skipTo + 1;
            }
        }
    }
}