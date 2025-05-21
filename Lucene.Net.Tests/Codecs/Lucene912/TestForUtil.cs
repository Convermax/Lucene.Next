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
public class TestForUtil : LuceneTestCase
{
    public virtual void TestEncodeDecode()
    {
        int iterations = RandomNumbers.RandomIntBetween(Random(), 50, 1000);
        int[] values = new int[iterations * ForUtil.BLOCK_SIZE];
        for (int i = 0; i < iterations; ++i)
        {
            int bpv = TestUtil.NextInt(Random(), 1, 31);
            for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
            {
                values[i * ForUtil.BLOCK_SIZE + j] = RandomNumbers.RandomIntBetween(Random(), 0, (int)(PackedInts.MaxValue(bpv)));
            }
        }

        Org.Apache.Lucene.Store.Directory d = new ByteBuffersDirectory();
        long endPointer;
        {
            // encode
            Org.Apache.Lucene.Store.IndexOutput @out = d.CreateOutput("test.bin", IOContext.DEFAULT);
            ForUtil forUtil = new ForUtil();
            for (int i = 0; i < iterations; ++i)
            {
                long[] source = new long[ForUtil.BLOCK_SIZE];
                long or = 0;
                for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
                {
                    source[j] = values[i * ForUtil.BLOCK_SIZE + j];
                    or |= source[j];
                }

                int bpv = PackedInts.BitsRequired(or);
                @out.WriteByte((byte)(bpv));
                forUtil.Encode(source, bpv, @out);
            }

            endPointer = @out.GetFilePointer();
            @out.Dispose();
        }

        {
            // decode
            IndexInput @in = d.OpenInput("test.bin", IOContext.READONCE);
            PostingDecodingUtil pdu = Lucene912PostingsReader.VECTORIZATION_PROVIDER.NewPostingDecodingUtil(@in);
            ForUtil forUtil = new ForUtil();
            for (int i = 0; i < iterations; ++i)
            {
                int bitsPerValue = @in.ReadByte();
                long currentFilePointer = @in.GetFilePointer();
                long[] restored = new long[ForUtil.BLOCK_SIZE];
                forUtil.Decode(bitsPerValue, pdu, restored);
                int[] ints = new int[ForUtil.BLOCK_SIZE];
                for (int j = 0; j < ForUtil.BLOCK_SIZE; ++j)
                {
                    ints[j] = Math.ToIntExact(restored[j]);
                }

                AssertArrayEquals(Arrays.ToString(ints), ArrayUtil.CopyOfSubArray(values, i * ForUtil.BLOCK_SIZE, (i + 1) * ForUtil.BLOCK_SIZE), ints);
                AssertEquals(ForUtil.NumBytes(bitsPerValue), @in.GetFilePointer() - currentFilePointer);
            }

            AssertEquals(endPointer, @in.GetFilePointer());
            @in.Dispose();
        }

        d.Dispose();
    }
}