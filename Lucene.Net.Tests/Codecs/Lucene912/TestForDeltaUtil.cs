using Org.Apache.Lucene.Internal.Vectorization;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestForDeltaUtil : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        int iterations = RandomNumbers.RandomIntBetween(Random(), 50, 1000);
        int[] values = new int[iterations * ForUtil.BLOCK_SIZE];
        for (int i = 0; i < iterations; ++i)
        {
            int bpv = TestUtil.NextInt(Random(), 1, 31 - 7);
            for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
            {
                values[i * ForUtil.BLOCK_SIZE + j] = RandomNumbers.RandomIntBetween(Random(), 1, (int)(PackedInts.MaxValue(bpv)));
            }
        }

        Org.Apache.Lucene.Store.Directory d = new ByteBuffersDirectory();
        long endPointer;
        {
            // encode
            Org.Apache.Lucene.Store.IndexOutput @out = d.CreateOutput("test.bin", IOContext.DEFAULT);
            ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
            for (int i = 0; i < iterations; ++i)
            {
                long[] source = new long[ForUtil.BLOCK_SIZE];
                for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
                {
                    source[j] = values[i * ForUtil.BLOCK_SIZE + j];
                }

                forDeltaUtil.EncodeDeltas(source, @out);
            }

            endPointer = @out.GetFilePointer();
            @out.Dispose();
        }

        {
            // decode
            IndexInput @in = d.OpenInput("test.bin", IOContext.READONCE);
            PostingDecodingUtil pdu = Lucene912PostingsReader.VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
            ForDeltaUtil forDeltaUtil = new ForDeltaUtil();
            for (int i = 0; i < iterations; ++i)
            {
                long @base = 0;
                long[] restored = new long[ForUtil.BLOCK_SIZE];
                forDeltaUtil.DecodeAndPrefixSum(pdu, @base, restored);
                long[] expected = new long[ForUtil.BLOCK_SIZE];
                for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
                {
                    expected[j] = values[i * ForUtil.BLOCK_SIZE + j];
                    if (j > 0)
                    {
                        expected[j] += expected[j - 1];
                    }
                    else
                    {
                        expected[j] += @base;
                    }
                }

                AssertArrayEquals(Arrays.ToString(restored), expected, restored);
            }

            AssertEquals(endPointer, @in.GetFilePointer());
            @in.Dispose();
        }

        d.Dispose();
    }
}