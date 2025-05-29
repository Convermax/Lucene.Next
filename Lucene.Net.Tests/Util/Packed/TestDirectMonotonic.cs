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
public class TestDirectMonotonic : LuceneTestCase
{
    public virtual void TestValidation()
    {
        ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => DirectMonotonicWriter.GetInstance(null, null, -1, 10)));
        AssertEquals("numValues can't be negative, got -1", e.GetMessage());
        e = ExpectThrows(typeof(ArgumentException), (() => DirectMonotonicWriter.GetInstance(null, null, 10, 1)));
        AssertEquals("blockShift must be in [2-22], got 1", e.GetMessage());
        e = ExpectThrows(typeof(ArgumentException), (() => DirectMonotonicWriter.GetInstance(null, null, 1L << 40, 5)));
        AssertEquals("blockShift is too low for the provided number of values: blockShift=5, numValues=1099511627776, MAX_ARRAY_LENGTH=" + ArrayUtil.MAX_ARRAY_LENGTH, e.GetMessage());
    }

    public virtual void TestEmpty()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int blockShift = TestUtil.NextInt(Random(), DirectMonotonicWriter.MIN_BLOCK_SHIFT, DirectMonotonicWriter.MAX_BLOCK_SHIFT);
        long dataLength;
        using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
        {
            DirectMonotonicWriter w = DirectMonotonicWriter.GetInstance(metaOut, dataOut, 0, blockShift);
            w.Finish();
            dataLength = dataOut.GetFilePointer();
        }

        using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
        using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
        {
            DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, 0, blockShift);
            DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0, dataLength)); // no exception
        }

        dir.Dispose();
    }

    public virtual void TestSimple()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int blockShift = 2;
        IList<long> actualValues = DummyArrays.AsList(1L, 2L, 5L, 7L, 8L, 100L);
        int numValues = actualValues.Count;
        long dataLength;
        using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
        {
            DirectMonotonicWriter w = DirectMonotonicWriter.GetInstance(metaOut, dataOut, numValues, blockShift);
            foreach (long v in actualValues)
            {
                w.Add(v);
            }

            w.Finish();
            dataLength = dataOut.GetFilePointer();
        }

        using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
        using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
        {
            DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, numValues, blockShift);
            Org.Apache.Lucene.Util.LongValues values = DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0, dataLength));
            for (int i = 0; i < numValues; ++i)
            {
                long v = values[i];
                AssertEquals(actualValues[i].LongValue(), v);
            }
        }

        dir.Dispose();
    }

    public virtual void TestConstantSlope()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int blockShift = TestUtil.NextInt(Random(), DirectMonotonicWriter.MIN_BLOCK_SHIFT, DirectMonotonicWriter.MAX_BLOCK_SHIFT);
        int numValues = TestUtil.NextInt(Random(), 1, 1 << 20);
        long min = Random().NextLong();
        long inc = Random().NextInt(1 << Random().NextInt(20));
        IList<long> actualValues = new List();
        for (int i = 0; i < numValues; ++i)
        {
            actualValues.Add(min + inc * i);
        }

        long dataLength;
        using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
        {
            DirectMonotonicWriter w = DirectMonotonicWriter.GetInstance(metaOut, dataOut, numValues, blockShift);
            foreach (long v in actualValues)
            {
                w.Add(v);
            }

            w.Finish();
            dataLength = dataOut.GetFilePointer();
        }

        using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
        using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
        {
            DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, numValues, blockShift);
            Org.Apache.Lucene.Util.LongValues values = DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0, dataLength));
            for (int i = 0; i < numValues; ++i)
            {
                AssertEquals(actualValues[i].LongValue(), values[i]);
            }

            AssertEquals(0, dataIn.GetFilePointer());
        }

        dir.Dispose();
    }

    public virtual void TestZeroValuesSmallBlobShift()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int numValues = TestUtil.NextInt(Random(), 8, 1 << 20);
        // use blockShift < log2(numValues)
        int blockShift = TestUtil.NextInt(Random(), DirectMonotonicWriter.MIN_BLOCK_SHIFT, Math.ToIntExact(Math.Round(Math.Log(numValues) / Math.Log(2))) - 1);
        long dataLength;
        using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
        {
            DirectMonotonicWriter w = DirectMonotonicWriter.GetInstance(metaOut, dataOut, numValues, blockShift);
            for (int i = 0; i < numValues; i++)
            {
                w.Add(0);
            }

            w.Finish();
            dataLength = dataOut.GetFilePointer();
        }

        using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
        using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
        {
            DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, numValues, blockShift);
            AssertEquals(metaIn.Length(), metaIn.GetFilePointer());
            // read meta again and assert singleton Meta#SINGLE_ZERO_BLOCK instance is read every time
            metaIn.Seek(0L);
            AssertSame(meta, DirectMonotonicReader.LoadMeta(metaIn, numValues, blockShift));
            Org.Apache.Lucene.Util.LongValues values = DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0, dataLength));
            for (int i = 0; i < numValues; ++i)
            {
                AssertEquals(0, values[i]);
            }

            AssertEquals(0, dataIn.GetFilePointer());
        }

        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        DoTestRandom(false);
    }

    public virtual void TestRandomMerging()
    {
        DoTestRandom(true);
    }

    private void DoTestRandom(bool merging)
    {
        Random random = Random();
        int iters = AtLeast(random, 3);
        for (int iter = 0; iter < iters; ++iter)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            int blockShift = TestUtil.NextInt(random, DirectMonotonicWriter.MIN_BLOCK_SHIFT, DirectMonotonicWriter.MAX_BLOCK_SHIFT);
            int maxNumValues = 1 << 20;
            int numValues;
            if (random.NextBoolean())
            {
                // random number
                numValues = TestUtil.NextInt(random, 1, maxNumValues);
            }
            else
            {
                // multiple of the block size
                int numBlocks = TestUtil.NextInt(random, 0, maxNumValues >>> blockShift);
                numValues = TestUtil.NextInt(random, 0, numBlocks) << blockShift;
            }

            IList<long> actualValues = new List();
            long previous = random.NextLong();
            if (numValues > 0)
            {
                actualValues.Add(previous);
            }

            for (int i = 1; i < numValues; ++i)
            {
                previous += random.NextInt(1 << random.NextInt(20));
                actualValues.Add(previous);
            }

            long dataLength;
            using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
            using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
            {
                DirectMonotonicWriter w = DirectMonotonicWriter.GetInstance(metaOut, dataOut, numValues, blockShift);
                foreach (long v in actualValues)
                {
                    w.Add(v);
                }

                w.Finish();
                dataLength = dataOut.GetFilePointer();
            }

            using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
            using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
            {
                DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, numValues, blockShift);
                Org.Apache.Lucene.Util.LongValues values = DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0, dataLength), merging);
                for (int i = 0; i < numValues; ++i)
                {
                    AssertEquals(actualValues[i].LongValue(), values[i]);
                }
            }

            dir.Dispose();
        }
    }

    public virtual void TestMonotonicBinarySearch()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            DoTestMonotonicBinarySearchAgainstLongArray(dir, new long[] { 4, 7, 8, 10, 19, 30, 55, 78, 100 }, 2);
        }
    }

    public virtual void TestMonotonicBinarySearchRandom()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            int iters = AtLeast(100);
            for (int iter = 0; iter < iters; ++iter)
            {
                int arrayLength = Random().NextInt(1 << Random().NextInt(14));
                long[] array = new long[arrayLength];
                long @base = Random().NextLong();
                int bpv = TestUtil.NextInt(Random(), 4, 61);
                for (int i = 0; i < array.Length; ++i)
                {
                    array[i] = @base + TestUtil.NextLong(Random(), 0, (1L << bpv) - 1);
                }

                DummyArrays.Sort(array);
                DoTestMonotonicBinarySearchAgainstLongArray(dir, array, TestUtil.NextInt(Random(), 2, 10));
            }
        }
    }

    private void DoTestMonotonicBinarySearchAgainstLongArray(Org.Apache.Lucene.Store.Directory dir, long[] array, int blockShift)
    {
        using (Org.Apache.Lucene.Store.IndexOutput metaOut = dir.CreateOutput("meta", IOContext.DEFAULT))
        using (Org.Apache.Lucene.Store.IndexOutput dataOut = dir.CreateOutput("data", IOContext.DEFAULT))
        {
            DirectMonotonicWriter writer = DirectMonotonicWriter.GetInstance(metaOut, dataOut, array.Length, blockShift);
            foreach (long l in array)
            {
                writer.Add(l);
            }

            writer.Finish();
        }

        using (IndexInput metaIn = dir.OpenInput("meta", IOContext.READONCE))
        using (IndexInput dataIn = dir.OpenInput("data", IOContext.DEFAULT))
        {
            DirectMonotonicReader.Meta meta = DirectMonotonicReader.LoadMeta(metaIn, array.Length, blockShift);
            DirectMonotonicReader reader = DirectMonotonicReader.GetInstance(meta, dataIn.RandomAccessSlice(0L, dir.FileLength("data")));
            if (array.Length == 0)
            {
                AssertEquals(-1, reader.BinarySearch(0, array.Length, 42L));
            }
            else
            {
                for (int i = 0; i < array.Length; ++i)
                {
                    long index = reader.BinarySearch(0, array.Length, array[i]);
                    AssertTrue(index >= 0);
                    AssertTrue(index < array.Length);
                    AssertEquals(array[i], array[(int)(index)]);
                }

                if (array[0] != long.MinValue)
                {
                    AssertEquals(-1, reader.BinarySearch(0, array.Length, array[0] - 1));
                }

                if (array[array.Length - 1] != long.MaxValue)
                {
                    AssertEquals(-1 - array.Length, reader.BinarySearch(0, array.Length, array[array.Length - 1] + 1));
                }

                for (int i = 0; i < array.Length - 2; ++i)
                {
                    if (array[i] + 1 < array[i + 1])
                    {
                        long intermediate = Random().NextBoolean() ? array[i] + 1 : array[i + 1] - 1;
                        long index = reader.BinarySearch(0, array.Length, intermediate);
                        AssertTrue(index < 0);
                        int insertionPoint = Math.ToIntExact(-1 - index);
                        AssertTrue(insertionPoint > 0);
                        AssertTrue(insertionPoint < array.Length);
                        AssertTrue(array[insertionPoint] > intermediate);
                        AssertTrue(array[insertionPoint - 1] < intermediate);
                    }
                }
            }
        }

        dir.DeleteFile("meta");
        dir.DeleteFile("data");
    }
}