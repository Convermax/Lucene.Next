using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Packed;
public class TestDirectPacked : LuceneTestCase
{
    /// <summary>
    /// simple encode/decode
    /// </summary>
    public virtual void TestSimple()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int bitsPerValue = DirectWriter.BitsRequired(2);
        Org.Apache.Lucene.Store.IndexOutput output = dir.CreateOutput("foo", IOContext.DEFAULT);
        DirectWriter writer = DirectWriter.GetInstance(output, 5, bitsPerValue);
        writer.Add(1);
        writer.Add(0);
        writer.Add(2);
        writer.Add(1);
        writer.Add(2);
        writer.Finish();
        output.Dispose();
        IndexInput input = dir.OpenInput("foo", IOContext.DEFAULT);
        Org.Apache.Lucene.Util.LongValues reader = DirectReader.GetInstance(input.RandomAccessSlice(0, input.Length()), bitsPerValue, 0);
        AssertEquals(1, reader[0]);
        AssertEquals(0, reader[1]);
        AssertEquals(2, reader[2]);
        AssertEquals(1, reader[3]);
        AssertEquals(2, reader[4]);
        input.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test exception is delivered if you add the wrong number of values
    /// </summary>
    public virtual void TestNotEnoughValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int bitsPerValue = DirectWriter.BitsRequired(2);
        Org.Apache.Lucene.Store.IndexOutput output = dir.CreateOutput("foo", IOContext.DEFAULT);
        DirectWriter writer = DirectWriter.GetInstance(output, 5, bitsPerValue);
        writer.Add(1);
        writer.Add(0);
        writer.Add(2);
        writer.Add(1);
        InvalidOperationException expected = ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            writer.Finish();
        }));
        AssertTrue(expected.GetMessage().StartsWith("Wrong number of values added"));
        output.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int bpv = 1; bpv <= 64; bpv++)
        {
            DoTestBpv(dir, bpv, 0, false);
        }

        dir.Dispose();
    }

    public virtual void TestRandomWithOffset()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int offset = TestUtil.NextInt(Random(), 1, 100);
        for (int bpv = 1; bpv <= 64; bpv++)
        {
            DoTestBpv(dir, bpv, offset, false);
        }

        dir.Dispose();
    }

    public virtual void TestRandomMerge()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int bpv = 1; bpv <= 64; bpv++)
        {
            DoTestBpv(dir, bpv, 0, true);
        }

        dir.Dispose();
    }

    public virtual void TestRandomMergeWithOffset()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int offset = TestUtil.NextInt(Random(), 1, 100);
        for (int bpv = 1; bpv <= 64; bpv++)
        {
            DoTestBpv(dir, bpv, offset, true);
        }

        dir.Dispose();
    }

    private void DoTestBpv(Org.Apache.Lucene.Store.Directory directory, int bpv, long offset, bool merge)
    {
        Random random = Random();
        int numIters = TEST_NIGHTLY ? 100 : 10;
        for (int i = 0; i < numIters; i++)
        {
            long[] original = RandomLongs(random, bpv);
            int bitsRequired = bpv == 64 ? 64 : DirectWriter.BitsRequired(1L << (bpv - 1));
            string name = "bpv" + bpv + "_" + i;
            Org.Apache.Lucene.Store.IndexOutput output = directory.CreateOutput(name, IOContext.DEFAULT);
            for (long j = 0; j < offset; ++j)
            {
                output.WriteByte((byte)(random.NextInt()));
            }

            DirectWriter writer = DirectWriter.GetInstance(output, original.Length, bitsRequired);
            for (int j = 0; j < original.Length; j++)
            {
                writer.Add(original[j]);
            }

            writer.Finish();
            output.Dispose();
            IndexInput input = directory.OpenInput(name, IOContext.DEFAULT);
            Org.Apache.Lucene.Util.LongValues reader;
            if (merge)
            {
                reader = DirectReader.GetMergeInstance(input.RandomAccessSlice(0, input.Length()), bitsRequired, offset, original.Length);
            }
            else
            {
                reader = DirectReader.GetInstance(input.RandomAccessSlice(0, input.Length()), bitsRequired, offset);
            }

            for (int j = 0; j < original.Length; j++)
            {
                AssertEquals("bpv=" + bpv, original[j], reader[j]);
            }

            input.Dispose();
        }
    }

    private long[] RandomLongs(Random random, int bpv)
    {
        int amount = random.NextInt(5000);
        long[] longs = new long[amount];
        long max = PackedInts.MaxValue(bpv);
        for (int i = 0; i < longs.Length; i++)
        {
            longs[i] = RandomNumbers.RandomLongBetween(random, 0, max);
        }

        return longs;
    }
}