using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
public class TestPForUtil : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        int iterations = RandomNumbers.RandomIntBetween(Random(), 50, 1000);
        int[] values = CreateTestData(iterations, 31);
        Org.Apache.Lucene.Store.Directory d = new ByteBuffersDirectory();
        long endPointer = EncodeTestData(iterations, values, d);
        ForUtil forUtil = new ForUtil();
        IndexInput @in = d.OpenInput("test.bin", IOContext.READONCE);
        PostingDecodingUtil pdu = Lucene912PostingsReader.VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
        PForUtil pforUtil = new PForUtil(forUtil);
        for (int i = 0; i < iterations; ++i)
        {
            if (Random().NextInt(5) == 0)
            {
                pforUtil.Skip(@in);
                continue;
            }

            long[] restored = new long[ForUtil.BLOCK_SIZE];
            pforUtil.Decode(pdu, restored);
            int[] ints = new int[ForUtil.BLOCK_SIZE];
            for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
            {
                ints[j] = Math.ToIntExact(restored[j]);
            }

            AssertArrayEquals(Arrays.ToString(ints), ArrayUtil.CopyOfSubArray(values, i * ForUtil.BLOCK_SIZE, (i + 1) * ForUtil.BLOCK_SIZE), ints);
        }

        AssertEquals(endPointer, @in.GetFilePointer());
        @in.Dispose();
        d.Dispose();
    }

    private int[] CreateTestData(int iterations, int maxBpv)
    {
        int[] values = new int[iterations * ForUtil.BLOCK_SIZE];
        for (int i = 0; i < iterations; ++i)
        {
            int bpv = TestUtil.NextInt(Random(), 0, maxBpv);
            for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
            {
                values[i * ForUtil.BLOCK_SIZE + j] = RandomNumbers.RandomIntBetween(Random(), 0, (int)(PackedInts.MaxValue(bpv)));
                if (Random().NextInt(100) == 0)
                {
                    int exceptionBpv;
                    if (Random().NextInt(10) == 0)
                    {
                        exceptionBpv = Math.Min(bpv + TestUtil.NextInt(Random(), 9, 16), maxBpv);
                    }
                    else
                    {
                        exceptionBpv = Math.Min(bpv + TestUtil.NextInt(Random(), 1, 8), maxBpv);
                    }

                    values[i * ForUtil.BLOCK_SIZE + j] |= Random().NextInt(1 << (exceptionBpv - bpv)) << bpv;
                }
            }
        }

        return values;
    }

    private long EncodeTestData(int iterations, int[] values, Org.Apache.Lucene.Store.Directory d)
    {
        Org.Apache.Lucene.Store.IndexOutput @out = d.CreateOutput("test.bin", IOContext.DEFAULT);
        PForUtil pforUtil = new PForUtil(new ForUtil());
        for (int i = 0; i < iterations; ++i)
        {
            long[] source = new long[ForUtil.BLOCK_SIZE];
            for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
            {
                source[j] = values[i * ForUtil.BLOCK_SIZE + j];
            }

            pforUtil.Encode(source, @out);
        }

        long endPointer = @out.GetFilePointer();
        @out.Dispose();
        return endPointer;
    }
}