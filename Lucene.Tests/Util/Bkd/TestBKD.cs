using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;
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

namespace Lucene.Util.Bkd;
public class TestBKD : LuceneTestCase
{
    protected virtual PointValues GetPointValues(IndexInput @in)
    {
        return new BKDReader(@in, @in, @in);
    }

    public virtual void TestBasicInts1D()
    {
        BKDConfig config = new BKDConfig(1, 1, 4, 2);
        using (Lucene.Store.Directory dir = GetDirectory(100))
        {
            BKDWriter w = new BKDWriter(100, dir, "tmp", config, 1.0F, 100);
            byte[] scratch = new byte[4];
            for (int docID = 0; docID < 100; docID++)
            {
                NumericUtils.IntToSortableBytes(docID, scratch, 0);
                w.Add(scratch, docID);
            }

            long indexFP;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
            {
                IORunnable finalizer = w.Finish(@out, @out, @out);
                indexFP = @out.GetFilePointer();
                finalizer();
            }

            using (IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT))
            {
                @in.Seek(indexFP);
                PointValues r = GetPointValues(@in);
                // Simple 1D range query:
                byte[][] queryMin = new byte[1][].Init(4);
                NumericUtils.IntToSortableBytes(42, queryMin[0], 0);
                byte[][] queryMax = new byte[1][].Init(4);
                NumericUtils.IntToSortableBytes(87, queryMax[0], 0);
                System.BitSet hits = new System.BitSet();
                r.Intersect(GetIntersectVisitor(hits, queryMin, queryMax, config));
                for (int docID = 0; docID < 100; docID++)
                {
                    bool expected = docID >= 42 && docID <= 87;
                    bool actual = hits[docID];
                    AssertEquals("docID=" + docID, expected, actual);
                }
            }
        }
    }

    public virtual void TestRandomIntsNDims()
    {
        int numDocs = AtLeast(1000);
        using (Lucene.Store.Directory dir = GetDirectory(numDocs))
        {
            int numDims = TestUtil.NextInt(Random(), 1, 5);
            int numIndexDims = TestUtil.NextInt(Random(), 1, numDims);
            int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 100);
            float maxMB = (float)(3.0) + (3 * Random().NextFloat());
            BKDConfig config = new BKDConfig(numDims, numIndexDims, 4, maxPointsInLeafNode);
            BKDWriter w = new BKDWriter(numDocs, dir, "tmp", config, maxMB, numDocs);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: numDims=" + numDims + " numIndexDims=" + numIndexDims + " numDocs=" + numDocs);
            }

            int[][] docs = new int[numDocs][];
            byte[] scratch = new byte[4 * numDims];
            int[] minValue = new int[numDims];
            int[] maxValue = new int[numDims];
            DummyArrays.Fill(minValue, int.MaxValue);
            DummyArrays.Fill(maxValue, int.MinValue);
            for (int docID = 0; docID < numDocs; docID++)
            {
                int[] values = new int[numDims];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  docID=" + docID);
                }

                for (int dim = 0; dim < numDims; dim++)
                {
                    values[dim] = Random().NextInt();
                    if (values[dim] < minValue[dim])
                    {
                        minValue[dim] = values[dim];
                    }

                    if (values[dim] > maxValue[dim])
                    {
                        maxValue[dim] = values[dim];
                    }

                    NumericUtils.IntToSortableBytes(values[dim], scratch, dim * sizeof(int));
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    " + dim + " -> " + values[dim]);
                    }
                }

                docs[docID] = values;
                w.Add(scratch, docID);
            }

            long indexFP;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
            {
                IORunnable finalizer = w.Finish(@out, @out, @out);
                indexFP = @out.GetFilePointer();
                finalizer();
            }

            using (IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT))
            {
                @in.Seek(indexFP);
                PointValues r = GetPointValues(@in);
                byte[] minPackedValue = r.GetMinPackedValue();
                byte[] maxPackedValue = r.GetMaxPackedValue();
                for (int dim = 0; dim < numIndexDims; dim++)
                {
                    AssertEquals(minValue[dim], NumericUtils.SortableBytesToInt(minPackedValue, dim * sizeof(int)));
                    AssertEquals(maxValue[dim], NumericUtils.SortableBytesToInt(maxPackedValue, dim * sizeof(int)));
                }

                int iters = AtLeast(100);
                for (int iter = 0; iter < iters; iter++)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("\nTEST: iter=" + iter);
                    }

                    // Random N dims rect query:
                    int[] queryMin = new int[numDims];
                    byte[][] queryMinBytes = new byte[numDims][].Init(4);
                    int[] queryMax = new int[numDims];
                    byte[][] queryMaxBytes = new byte[numDims][].Init(4);
                    for (int dim = 0; dim < numIndexDims; dim++)
                    {
                        queryMin[dim] = Random().NextInt();
                        queryMax[dim] = Random().NextInt();
                        if (queryMin[dim] > queryMax[dim])
                        {
                            int x = queryMin[dim];
                            queryMin[dim] = queryMax[dim];
                            queryMax[dim] = x;
                        }

                        NumericUtils.IntToSortableBytes(queryMin[dim], queryMinBytes[dim], 0);
                        NumericUtils.IntToSortableBytes(queryMax[dim], queryMaxBytes[dim], 0);
                    }

                    System.BitSet hits = new System.BitSet();
                    r.Intersect(GetIntersectVisitor(hits, queryMinBytes, queryMaxBytes, config));
                    for (int docID = 0; docID < numDocs; docID++)
                    {
                        int[] docValues = docs[docID];
                        bool expected = true;
                        for (int dim = 0; dim < numIndexDims; dim++)
                        {
                            int x = docValues[dim];
                            if (x < queryMin[dim] || x > queryMax[dim])
                            {
                                expected = false;
                                break;
                            }
                        }

                        bool actual = hits[docID];
                        AssertEquals("docID=" + docID, expected, actual);
                    }
                }
            }
        }
    }

    // Tests on N-dimensional points where each dimension is a BigInteger
    public virtual void TestBigIntNDims()
    {
        int numDocs = AtLeast(1000);
        using (Lucene.Store.Directory dir = GetDirectory(numDocs))
        {
            int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
            int numDims = TestUtil.NextInt(Random(), 1, 5);
            int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 100);
            float maxMB = (float)(3.0) + (3 * Random().NextFloat());
            BKDConfig config = new BKDConfig(numDims, numDims, numBytesPerDim, maxPointsInLeafNode);
            BKDWriter w = new BKDWriter(numDocs, dir, "tmp", config, maxMB, numDocs);
            BigInteger[][] docs = new BigInteger[numDocs][];
            byte[] scratch = new byte[numBytesPerDim * numDims];
            for (int docID = 0; docID < numDocs; docID++)
            {
                BigInteger[] values = new BigInteger[numDims];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  docID=" + docID);
                }

                for (int dim = 0; dim < numDims; dim++)
                {
                    values[dim] = RandomBigInt(numBytesPerDim);
                    NumericUtils.BigIntToSortableBytes(values[dim], numBytesPerDim, scratch, dim * numBytesPerDim);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    " + dim + " -> " + values[dim]);
                    }
                }

                docs[docID] = values;
                w.Add(scratch, docID);
            }

            long indexFP;
            using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
            {
                IORunnable finalizer = w.Finish(@out, @out, @out);
                indexFP = @out.GetFilePointer();
                finalizer();
            }

            using (IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT))
            {
                @in.Seek(indexFP);
                PointValues pointValues = GetPointValues(@in);
                int iters = AtLeast(100);
                for (int iter = 0; iter < iters; iter++)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("\nTEST: iter=" + iter);
                    }

                    // Random N dims rect query:
                    BigInteger[] queryMin = new BigInteger[numDims];
                    byte[][] queryMinBytes = new byte[numDims][].Init(numBytesPerDim);
                    BigInteger[] queryMax = new BigInteger[numDims];
                    byte[][] queryMaxBytes = new byte[numDims][].Init(numBytesPerDim);
                    for (int dim = 0; dim < numDims; dim++)
                    {
                        queryMin[dim] = RandomBigInt(numBytesPerDim);
                        queryMax[dim] = RandomBigInt(numBytesPerDim);
                        if (queryMin[dim].CompareTo(queryMax[dim]) > 0)
                        {
                            BigInteger x = queryMin[dim];
                            queryMin[dim] = queryMax[dim];
                            queryMax[dim] = x;
                        }

                        NumericUtils.BigIntToSortableBytes(queryMin[dim], numBytesPerDim, queryMinBytes[dim], 0);
                        NumericUtils.BigIntToSortableBytes(queryMax[dim], numBytesPerDim, queryMaxBytes[dim], 0);
                    }

                    System.BitSet hits = new System.BitSet();
                    pointValues.Intersect(GetIntersectVisitor(hits, queryMinBytes, queryMaxBytes, config));
                    for (int docID = 0; docID < numDocs; docID++)
                    {
                        BigInteger[] docValues = docs[docID];
                        bool expected = true;
                        for (int dim = 0; dim < numDims; dim++)
                        {
                            BigInteger x = docValues[dim];
                            if (x.CompareTo(queryMin[dim]) < 0 || x.CompareTo(queryMax[dim]) > 0)
                            {
                                expected = false;
                                break;
                            }
                        }

                        bool actual = hits[docID];
                        AssertEquals("docID=" + docID, expected, actual);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Make sure we close open files, delete temp files, etc., on exception
    /// </summary>
    public virtual void TestWithExceptions()
    {
        int numDocs = AtLeast(10000);
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
        }

        double maxMBHeap = 0.05;
        // Keep retrying until we 1) we allow a big enough heap, and 2) we hit a random IOExc from MDW:
        bool done = false;
        while (done == false)
        {
            MockDirectoryWrapper dir = NewMockFSDirectory(CreateTempDir());
            try
            {
                dir.SetRandomIOExceptionRate(0.05);
                dir.SetRandomIOExceptionRateOnOpen(0.05);
                Verify(dir, docValues, null, numDataDims, numIndexDims, numBytesPerDim, 50, maxMBHeap);
            }
            catch (ArgumentException iae)
            {
                // This just means we got a too-small maxMB for the maxPointsInLeafNode; just retry w/ more
                // heap
                AssertTrue(iae.GetMessage().Contains("either increase maxMBSortInHeap or decrease maxPointsInLeafNode"));
                maxMBHeap *= 1.25;
            }
            catch (System.IO.IOException ioe)
            {
                if (ioe.GetMessage().Contains("a random IOException"))
                {
                    // BKDWriter should fully clean up after itself:
                    done = true;
                }
                else
                {
                    throw;
                }
            }

            string[] files = DummyArrays.Stream(dir.ListAll()).Filter(((file) => !ExtrasFS.IsExtra(file))).ToArray();
            AssertTrue("files=" + DummyArrays.ToString(files), files.Length == 0);
            dir.Dispose();
        }
    }

    public virtual void TestRandomBinaryTiny()
    {
        DoTestRandomBinary(10);
    }

    public virtual void TestRandomBinaryMedium()
    {
        DoTestRandomBinary(10000);
    }

    [Nightly]
    public virtual void TestRandomBinaryBig()
    {
        DoTestRandomBinary(200000);
    }

    public virtual void TestTooLittleHeap()
    {
        using (Lucene.Store.Directory dir = GetDirectory(0))
        {
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                new BKDWriter(1, dir, "bkd", new BKDConfig(1, 1, 16, 1000000), 0.001, 0);
            }));
            AssertTrue(expected.GetMessage().Contains("either increase maxMBSortInHeap or decrease maxPointsInLeafNode"));
        }
    }

    private void DoTestRandomBinary(int count)
    {
        int numDocs = TestUtil.NextInt(Random(), count, count * 2);
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    public virtual void TestAllEqual()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            if (docID == 0)
            {
                byte[][] values = new byte[numDataDims][];
                for (int dim = 0; dim < numDataDims; dim++)
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }

                docValues[docID] = values;
            }
            else
            {
                docValues[docID] = docValues[0];
            }
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    public virtual void TestIndexDimEqualDataDimDifferent()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 2, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims - 1), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        byte[][][] docValues = new byte[numDocs][][];
        byte[][] indexDimensions = new byte[numDataDims][];
        for (int dim = 0; dim < numIndexDims; dim++)
        {
            indexDimensions[dim] = new byte[numBytesPerDim];
            Random().NextBytes(indexDimensions[dim]);
        }

        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                values[dim] = indexDimensions[dim];
            }

            for (int dim = numIndexDims; dim < numDataDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    public virtual void TestOneDimEqual()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        int theEqualDim = Random().NextInt(numDataDims);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
            if (docID > 0)
            {
                docValues[docID][theEqualDim] = docValues[0][theEqualDim];
            }
        }

        // Use a small number of points in leaf blocks to trigger a lot of splitting
        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim, TestUtil.NextInt(Random(), 20, 50));
    }

    // This triggers the logic that makes sure all dimensions get indexed
    // by looking at how many times each dim has been split
    public virtual void TestOneDimLowCard()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 2, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 2, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(10000);
        int theLowCardDim = Random().NextInt(numDataDims);
        byte[] value1 = new byte[numBytesPerDim];
        Random().NextBytes(value1);
        byte[] value2 = (byte[])value1.Clone();
        if (value2[numBytesPerDim - 1] == 0 || Random().NextBoolean())
        {
            value2[numBytesPerDim - 1]++;
        }
        else
        {
            value2[numBytesPerDim - 1]--;
        }

        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                if (dim == theLowCardDim)
                {
                    values[dim] = Random().NextBoolean() ? value1 : value2;
                }
                else
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }
            }

            docValues[docID] = values;
        }

        // Use a small number of points in leaf blocks to trigger a lot of splitting
        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim, TestUtil.NextInt(Random(), 20, 50));
    }

    // this should trigger run-length compression with lengths that are greater than 255
    public virtual void TestOneDimTwoValues()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        int theDim = Random().NextInt(numDataDims);
        byte[] value1 = new byte[numBytesPerDim];
        Random().NextBytes(value1);
        byte[] value2 = new byte[numBytesPerDim];
        Random().NextBytes(value2);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                if (dim == theDim)
                {
                    values[dim] = Random().NextBoolean() ? value1 : value2;
                }
                else
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }
            }

            docValues[docID] = values;
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    // this should trigger low cardinality leaves
    public virtual void TestRandomFewDifferentValues()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(10000);
        int cardinality = TestUtil.NextInt(Random(), 2, 100);
        byte[][][] values = new byte[cardinality][][].Init(numDataDims, numBytesPerDim);
        for (int i = 0; i < cardinality; i++)
        {
            for (int j = 0; j < numDataDims; j++)
            {
                Random().NextBytes(values[i][j]);
            }
        }

        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            docValues[docID] = values[Random().NextInt(cardinality)];
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    public virtual void TestMultiValued()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, 30);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = Math.Min(TestUtil.NextInt(Random(), 1, numDataDims), PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        List<byte[][]> docValues = new List<byte[][]>();
        IList<int> docIDs = new List<int>();
        for (int docID = 0; docID < numDocs; docID++)
        {
            int numValuesInDoc = TestUtil.NextInt(Random(), 1, 5);
            for (int ord = 0; ord < numValuesInDoc; ord++)
            {
                docIDs.Add(docID);
                byte[][] values = new byte[numDataDims][];
                for (int dim = 0; dim < numDataDims; dim++)
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }

                docValues.Add(values);
            }
        }

        byte[][][] docValuesArray = docValues.ToArray();
        int[] docIDsArray = new int[docIDs.Count];
        for (int i = 0; i < docIDsArray.Length; i++)
        {
            docIDsArray[i] = docIDs[i];
        }

        Verify(docValuesArray, docIDsArray, numDataDims, numIndexDims, numBytesPerDim);
    }

    /// <summary>
    /// docIDs can be null, for the single valued case, else it maps value to docID
    /// </summary>
    private void Verify(byte[][][] docValues, int[] docIDs, int numDataDims, int numIndexDims, int numBytesPerDim)
    {
        Verify(docValues, docIDs, numDataDims, numIndexDims, numBytesPerDim, TestUtil.NextInt(Random(), 50, 1000));
    }

    private void Verify(byte[][][] docValues, int[] docIDs, int numDataDims, int numIndexDims, int numBytesPerDim, int maxPointsInLeafNode)
    {
        using (Lucene.Store.Directory dir = GetDirectory(docValues.Length))
        {
            double maxMB = (float)(3.0) + (3 * Random().NextDouble());
            Verify(dir, docValues, docIDs, numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode, maxMB);
        }
    }

    private void Verify(Lucene.Store.Directory dir, byte[][][] docValues, int[] docIDs, int numDataDims, int numIndexDims, int numBytesPerDim, int maxPointsInLeafNode, double maxMB)
    {
        int numValues = docValues.Length;
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numValues=" + numValues + " numDataDims=" + numDataDims + " numIndexDims=" + numIndexDims + " numBytesPerDim=" + numBytesPerDim + " maxPointsInLeafNode=" + maxPointsInLeafNode + " maxMB=" + maxMB);
        }

        IList<long> toMerge = null;
        IList<MergeState.DocMap> docMaps = null;
        int seg = 0;
        // we force sometimes to provide a bigger  point count
        long maxDocs = long.MinValue;
        if (Random().NextBoolean())
        {
            maxDocs = docValues.Length;
        }
        else
        {
            while (maxDocs < docValues.Length)
            {
                maxDocs = Random().NextLong();
            }
        }

        BKDWriter w = new BKDWriter(numValues, dir, "_" + seg, new BKDConfig(numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode), maxMB, maxDocs);
        Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT);
        IndexInput @in = null;
        bool success = false;
        try
        {
            byte[] scratch = new byte[numBytesPerDim * numDataDims];
            int lastDocIDBase = 0;
            bool useMerge = numDataDims == 1 && numValues >= 10 && Random().NextBoolean();
            int valuesInThisSeg;
            if (useMerge)
            {
                // Sometimes we will call merge with a single segment:
                valuesInThisSeg = TestUtil.NextInt(Random(), numValues / 10, numValues);
            }
            else
            {
                valuesInThisSeg = 0;
            }

            int segCount = 0;
            for (int ord = 0; ord < numValues; ord++)
            {
                int docID;
                if (docIDs == null)
                {
                    docID = ord;
                }
                else
                {
                    docID = docIDs[ord];
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("  ord=" + ord + " docID=" + docID + " lastDocIDBase=" + lastDocIDBase);
                }

                for (int dim = 0; dim < numDataDims; dim++)
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    " + dim + " -> " + new BytesRef(docValues[ord][dim]));
                    }

                    Array.Copy(docValues[ord][dim], 0, scratch, dim * numBytesPerDim, numBytesPerDim);
                }

                w.Add(scratch, docID - lastDocIDBase);
                segCount++;
                if (useMerge && segCount == valuesInThisSeg)
                {
                    if (toMerge == null)
                    {
                        toMerge = new List<long>();
                        docMaps = new List<MergeState.DocMap>();
                    }

                    int curDocIDBase = lastDocIDBase;
                    docMaps.Add(((docID1) => curDocIDBase + docID1));
                    IORunnable finalizer = w.Finish(@out, @out, @out);
                    toMerge.Add(@out.GetFilePointer());
                    finalizer();
                    valuesInThisSeg = TestUtil.NextInt(Random(), numValues / 10, numValues / 2);
                    segCount = 0;
                    seg++;
                    maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 1000);
                    maxMB = (float)(3.0) + (3 * Random().NextDouble());
                    w = new BKDWriter(numValues, dir, "_" + seg, new BKDConfig(numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode), maxMB, docValues.Length);
                    lastDocIDBase = docID;
                }
            }

            long indexFP;
            if (toMerge != null)
            {
                if (segCount > 0)
                {
                    IORunnable subfinalizer = w.Finish(@out, @out, @out);
                    toMerge.Add(@out.GetFilePointer());
                    subfinalizer();
                    int curDocIDBase = lastDocIDBase;
                    docMaps.Add(((docID) => curDocIDBase + docID));
                }

                @out.Dispose();
                @in = dir.OpenInput("bkd", IOContext.DEFAULT);
                seg++;
                w = new BKDWriter(numValues, dir, "_" + seg, new BKDConfig(numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode), maxMB, docValues.Length);
                IList<PointValues> readers = new List<PointValues>();
                foreach (long fp in toMerge)
                {
                    @in.Seek(fp);
                    readers.Add(GetPointValues(@in));
                }

                @out = dir.CreateOutput("bkd2", IOContext.DEFAULT);
                IORunnable finalizer = w.Merge(@out, @out, @out, docMaps, readers);
                indexFP = @out.GetFilePointer();
                finalizer();
                @out.Dispose();
                @in.Dispose();
                @in = dir.OpenInput("bkd2", IOContext.DEFAULT);
            }
            else
            {
                IORunnable finalizer = w.Finish(@out, @out, @out);
                indexFP = @out.GetFilePointer();
                finalizer();
                @out.Dispose();
                @in = dir.OpenInput("bkd", IOContext.DEFAULT);
            }

            @in.Seek(indexFP);
            PointValues pointValues = GetPointValues(@in);
            AssertSize(pointValues.GetPointTree());
            int iters = AtLeast(100);
            for (int iter = 0; iter < iters; iter++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: iter=" + iter);
                }

                // Random N dims rect query:
                byte[][] queryMin = new byte[numDataDims][];
                byte[][] queryMax = new byte[numDataDims][];
                for (int dim = 0; dim < numDataDims; dim++)
                {
                    queryMin[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(queryMin[dim]);
                    queryMax[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(queryMax[dim]);
                    if (DummyArrays.CompareUnsigned(queryMin[dim], 0, numBytesPerDim, queryMax[dim], 0, numBytesPerDim) > 0)
                    {
                        byte[] x = queryMin[dim];
                        queryMin[dim] = queryMax[dim];
                        queryMax[dim] = x;
                    }
                }

                System.BitSet expected = new System.BitSet();
                for (int ord = 0; ord < numValues; ord++)
                {
                    bool matches = true;
                    for (int dim = 0; dim < numIndexDims; dim++)
                    {
                        byte[] x = docValues[ord][dim];
                        if (DummyArrays.CompareUnsigned(x, 0, numBytesPerDim, queryMin[dim], 0, numBytesPerDim) < 0 || DummyArrays.CompareUnsigned(x, 0, numBytesPerDim, queryMax[dim], 0, numBytesPerDim) > 0)
                        {
                            matches = false;
                            break;
                        }
                    }

                    if (matches)
                    {
                        int docID;
                        if (docIDs == null)
                        {
                            docID = ord;
                        }
                        else
                        {
                            docID = docIDs[ord];
                        }

                        expected.Set(docID);
                    }
                }

                BKDConfig config = new BKDConfig(numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode);
                System.BitSet hits = new System.BitSet();
                pointValues.Intersect(GetIntersectVisitor(hits, queryMin, queryMax, config));
                AssertHits(hits, expected);
                hits.Clear();
                pointValues.GetPointTree().VisitDocValues(GetIntersectVisitor(hits, queryMin, queryMax, config));
                AssertHits(hits, expected);
            }

            @in.Dispose();
            dir.DeleteFile("bkd");
            if (toMerge != null)
            {
                dir.DeleteFile("bkd2");
            }

            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(w, @in, @out);
                IOUtils.DeleteFilesIgnoringExceptions(dir, "bkd", "bkd2");
            }
        }
    }

    private void AssertSize(PointValues.PointTree tree)
    {
        PointValues.PointTree clone = tree.Clone();
        AssertEquals(clone.Size(), tree.Size());
        // rarely continue with the clone tree
        tree = Rarely() ? clone : tree;
        long[] visitDocIDSize = new long[]
        {
            0
        };
        long[] visitDocValuesSize = new long[]
        {
            0
        };
        Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor(visitDocIDSize, visitDocValuesSize);
        if (Random().NextBoolean())
        {
            tree.VisitDocIDs(visitor);
            tree.VisitDocValues(visitor);
        }
        else
        {
            tree.VisitDocValues(visitor);
            tree.VisitDocIDs(visitor);
        }

        AssertEquals(visitDocIDSize[0], visitDocValuesSize[0]);
        AssertEquals(visitDocIDSize[0], tree.Size());
        if (tree.MoveToChild())
        {
            do
            {
                RandomPointTreeNavigation(tree);
                AssertSize(tree);
            }
            while (tree.MoveToSibling());
            tree.MoveToParent();
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            visitDocIDSize[0]++;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            visitDocValuesSize[0]++;
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        private readonly long[] visitDocIDSize;
        private readonly long[] visitDocValuesSize;
        public AnonymousLuceneIndexPointValuesIntersectVisitor(long[] visitDocIDSize, long[] visitDocValuesSize)
        {
            this.visitDocIDSize = visitDocIDSize;
            this.visitDocValuesSize = visitDocValuesSize;
        }
    }

    private void RandomPointTreeNavigation(PointValues.PointTree tree)
    {
        byte[] minPackedValue = (byte[])tree.GetMinPackedValue().Clone();
        byte[] maxPackedValue = (byte[])tree.GetMaxPackedValue().Clone();
        long size = tree.Size();
        if (Random().NextBoolean() && tree.MoveToChild())
        {
            RandomPointTreeNavigation(tree);
            if (Random().NextBoolean() && tree.MoveToSibling())
            {
                RandomPointTreeNavigation(tree);
            }

            tree.MoveToParent();
        }

        // we always finish on the same node we started
        AssertArrayEquals(minPackedValue, tree.GetMinPackedValue());
        AssertArrayEquals(maxPackedValue, tree.GetMaxPackedValue());
        AssertEquals(size, tree.Size());
    }

    private void AssertHits(System.BitSet hits, System.BitSet expected)
    {
        int limit = Math.Max(expected.Count(), hits.Count());
        for (int docID = 0; docID < limit; docID++)
        {
            AssertEquals("docID=" + docID, expected[docID], hits[docID]);
        }
    }

    private Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(System.BitSet hits, byte[][] queryMin, byte[][] queryMax, BKDConfig config)
    {
        return new AnonymousLuceneIndexPointValuesIntersectVisitor1(hits, config, queryMin, queryMax);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : IntersectVisitor
    {
        public override void Visit(int docID)
        {
            hits.Set(docID); // System.out.println("visit docID=" + docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            // System.out.println("visit check docID=" + docID);
            for (int dim = 0; dim < config.numIndexDims; dim++)
            {
                if (DummyArrays.CompareUnsigned(packedValue, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMin[dim], 0, config.bytesPerDim) < 0 || DummyArrays.CompareUnsigned(packedValue, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMax[dim], 0, config.bytesPerDim) > 0)
                {
                    // System.out.println("  no");
                    return;
                }
            }

            // System.out.println("  yes");
            hits.Set(docID);
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (Random().NextBoolean())
            {
                // check the default method is correct
                ((IntersectVisitor)this).DefaultVisit(iterator, packedValue);
            }
            else
            {
                AssertEquals(iterator.DocID(), -1);
                int cost = checked((int)iterator.Cost());
                int numberOfPoints = 0;
                int docID;
                while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                {
                    AssertEquals(iterator.DocID(), docID);
                    Visit(docID, packedValue);
                    numberOfPoints++;
                }

                AssertEquals(cost, numberOfPoints);
                AssertEquals(iterator.DocID(), DocIdSetIterator.NO_MORE_DOCS);
                AssertEquals(iterator.NextDoc(), DocIdSetIterator.NO_MORE_DOCS);
                AssertEquals(iterator.DocID(), DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            bool crosses = false;
            for (int dim = 0; dim < config.numIndexDims; dim++)
            {
                if (DummyArrays.CompareUnsigned(maxPacked, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMin[dim], 0, config.bytesPerDim) < 0 || DummyArrays.CompareUnsigned(minPacked, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMax[dim], 0, config.bytesPerDim) > 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }
                else if (DummyArrays.CompareUnsigned(minPacked, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMin[dim], 0, config.bytesPerDim) < 0 || DummyArrays.CompareUnsigned(maxPacked, dim * config.bytesPerDim, dim * config.bytesPerDim + config.bytesPerDim, queryMax[dim], 0, config.bytesPerDim) > 0)
                {
                    crosses = true;
                }
            }

            if (crosses)
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                return Relation.CELL_INSIDE_QUERY;
            }
        }

        private readonly System.BitSet hits;
        private readonly BKDConfig config;
        private readonly byte[][] queryMin;
        private readonly byte[][] queryMax;
        public AnonymousLuceneIndexPointValuesIntersectVisitor1(System.BitSet hits, BKDConfig config, byte[][] queryMin, byte[][] queryMax)
        {
            this.hits = hits;
            this.config = config;
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    private BigInteger RandomBigInt(int numBytes)
    {
        BigInteger x = NumberUtils.CreateBigInteger(numBytes * 8 - 1, Random());
        if (Random().NextBoolean())
        {
            x = x.Negate();
        }

        return x;
    }

    private Lucene.Store.Directory GetDirectory(int numPoints)
    {
        Lucene.Store.Directory dir;
        if (numPoints > 100000)
        {
            dir = NewFSDirectory(CreateTempDir("TestBKDTree"));
        }
        else
        {
            dir = NewDirectory();
        }

        return dir;
    }

    /// <summary>
    /// Make sure corruption on an input sort file is caught, even if BKDWriter doesn't get angry
    /// </summary>
    public virtual void TestBitFlippedOnPartition1()
    {
        // Generate fixed data set:
        int numDocs = AtLeast(10000);
        int numBytesPerDim = 4;
        int numDims = 3;
        byte[][][] docValues = new byte[numDocs][][];
        byte counter = 0;
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDims][];
            for (int dim = 0; dim < numDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                for (int i = 0; i < values[dim].Length; i++)
                {
                    values[dim][i] = counter;
                    counter++;
                }
            }

            docValues[docID] = values;
        }

        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory(dir0);
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                Verify(dir, docValues, null, numDims, numDims, numBytesPerDim, 50, 0.1);
            }));
            AssertTrue(e.GetMessage().Contains("checksum failed (hardware problem?)"));
        }
    }

    private sealed class AnonymousFilterDirectory : FilterDirectory
    {
        private readonly Store.Directory dir0;
        internal bool corrupted;
        public AnonymousFilterDirectory(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            if (corrupted == false && prefix.Equals("_0") && suffix.Equals("bkd_left0"))
            {
                corrupted = true;
                return new CorruptingIndexOutput(dir0, 22, @out);
            }
            else
            {
                return @out;
            }
        }
    }

    /// <summary>
    /// Make sure corruption on a recursed partition is caught, when BKDWriter does get angry
    /// </summary>
    public virtual void TestBitFlippedOnPartition2()
    {
        // Generate fixed data set:
        int numDocs = AtLeast(10000);
        int numBytesPerDim = 4;
        int numDims = 3;
        byte[][][] docValues = new byte[numDocs][][];
        byte counter = 0;
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDims][];
            for (int dim = 0; dim < numDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                for (int i = 0; i < values[dim].Length; i++)
                {
                    values[dim][i] = counter;
                    counter++;
                }
            }

            docValues[docID] = values;
        }

        using (Lucene.Store.Directory dir0 = NewMockDirectory())
        {
            Lucene.Store.Directory dir = new AnonymousFilterDirectory1(dir0);
            Exception t = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), (() =>
            {
                Verify(dir, docValues, null, numDims, numDims, numBytesPerDim, 50, 0.1);
            }));
            AssertCorruptionDetected(t);
        }
    }

    private sealed class AnonymousFilterDirectory1 : FilterDirectory
    {
        private readonly Store.Directory dir0;
        internal bool corrupted;
        public AnonymousFilterDirectory1(Store.Directory dir0) : base(dir0)
        {
            this.dir0 = dir0;
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            Lucene.Store.IndexOutput @out = @in.CreateTempOutput(prefix, suffix, context);
            // System.out.println("prefix=" + prefix + " suffix=" + suffix);
            if (corrupted == false && suffix.Equals("bkd_left0"))
            {
                // System.out.println("now corrupt byte=" + x + " prefix=" + prefix + " suffix=" +
                // suffix);
                corrupted = true;
                return new CorruptingIndexOutput(dir0, 22072, @out);
            }
            else
            {
                return @out;
            }
        }
    }

    private void AssertCorruptionDetected(Exception t)
    {
        if (t is Lucene.Index.CorruptIndexException)
        {
            if (t.GetMessage().Contains("checksum failed (hardware problem?)"))
            {
                return;
            }
        }

        foreach (Exception suppressed in t.GetSuppressed())
        {
            if (suppressed is Lucene.Index.CorruptIndexException)
            {
                if (suppressed.GetMessage().Contains("checksum failed (hardware problem?)"))
                {
                    return;
                }
            }
        }

        Fail("did not see a suppressed CorruptIndexException");
    }

    public virtual void TestTieBreakOrder()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = 10000;
            BKDWriter w = new BKDWriter(numDocs + 1, dir, "tmp", new BKDConfig(1, 1, sizeof(int), 2), 0.01F, numDocs);
            for (int i = 0; i < numDocs; i++)
            {
                w.Add(new byte[sizeof(int)], i);
            }

            Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT);
            IORunnable finalizer = w.Finish(@out, @out, @out);
            long fp = @out.GetFilePointer();
            finalizer();
            @out.Dispose();
            IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT);
            @in.Seek(fp);
            PointValues r = GetPointValues(@in);
            r.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor2());
            @in.Dispose();
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor2 : Lucene.Index.PointValues.IntersectVisitor
    {
        internal int lastDocID = -1;
        public override void Visit(int docID)
        {
            AssertTrue("lastDocID=" + lastDocID + " docID=" + docID, docID > lastDocID);
            lastDocID = docID;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            Visit(docID);
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    public virtual void TestCheckDataDimOptimalOrder()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numValues = AtLeast(5000);
        int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 500);
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 4);
        double maxMB = (float)(3.0) + (3 * Random().NextDouble());
        int numIndexDims = TestUtil.NextInt(Random(), 1, 8);
        int numDataDims = TestUtil.NextInt(Random(), numIndexDims, 8);
        byte[] pointValue1 = new byte[numDataDims * numBytesPerDim];
        byte[] pointValue2 = new byte[numDataDims * numBytesPerDim];
        Random().NextBytes(pointValue1);
        Random().NextBytes(pointValue2);
        // equal index dimensions but different data dimensions
        for (int i = 0; i < numIndexDims; i++)
        {
            Array.Copy(pointValue1, i * numBytesPerDim, pointValue2, i * numBytesPerDim, numBytesPerDim);
        }

        BKDWriter w = new BKDWriter(2 * numValues, dir, "_temp", new BKDConfig(numDataDims, numIndexDims, numBytesPerDim, maxPointsInLeafNode), maxMB, 2 * numValues);
        for (int i = 0; i < numValues; ++i)
        {
            w.Add(pointValue1, i);
            w.Add(pointValue2, i);
        }

        long indexFP;
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
        {
            IORunnable finalizer = w.Finish(@out, @out, @out);
            indexFP = @out.GetFilePointer();
            finalizer();
            w.Dispose();
        }

        IndexInput pointsIn = dir.OpenInput("bkd", IOContext.DEFAULT);
        pointsIn.Seek(indexFP);
        PointValues points = GetPointValues(pointsIn);
        points.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor3(numDataDims, numBytesPerDim));
        pointsIn.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor3 : Lucene.Index.PointValues.IntersectVisitor
    {
        internal byte[] previous = null;
        internal bool hasChanged = false;
        private int numDataDims;
        private int numBytesPerDim;

        public AnonymousLuceneIndexPointValuesIntersectVisitor3(int numDataDims, int numBytesPerDim)
        {
            this.numDataDims = numDataDims;
            this.numBytesPerDim = numBytesPerDim;
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (previous == null)
            {
                previous = new byte[numDataDims * numBytesPerDim];
                Array.Copy(packedValue, 0, previous, 0, numDataDims * numBytesPerDim);
            }
            else
            {
                int mismatch = DummyArrays.Mismatch(packedValue, previous);
                if (mismatch != -1)
                {
                    if (hasChanged == false)
                    {
                        hasChanged = true;
                        Array.Copy(packedValue, 0, previous, 0, numDataDims * numBytesPerDim);
                    }
                    else
                    {
                        Fail("Points are not in optimal order");
                    }
                }
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    // TODO: can this use less docs?
    [Nightly]
    public virtual void Test2DLongOrdsOffline()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = 100000;
            BKDWriter w = new BKDWriter(numDocs + 1, dir, "tmp", new BKDConfig(2, 2, sizeof(int), 2), 0.01F, numDocs);
            byte[] buffer = new byte[2 * sizeof(int)];
            for (int i = 0; i < numDocs; i++)
            {
                Random().NextBytes(buffer);
                w.Add(buffer, i);
            }

            Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT);
            IORunnable finalizer = w.Finish(@out, @out, @out);
            long fp = @out.GetFilePointer();
            finalizer();
            @out.Dispose();
            IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT);
            @in.Seek(fp);
            PointValues r = GetPointValues(@in);
            int[] count = new int[1];
            r.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor4(count));
            AssertEquals(numDocs, count[0]);
            @in.Dispose();
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor4 : Lucene.Index.PointValues.IntersectVisitor
    {
        private int[] count;

        public AnonymousLuceneIndexPointValuesIntersectVisitor4(int[] count)
        {
            this.count = count;
        }

        public override void Visit(int docID)
        {
            count[0]++;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            Visit(docID);
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            if (Random().NextInt(7) == 1)
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                return Relation.CELL_INSIDE_QUERY;
            }
        }
    }

    // Claims 16 bytes per dim, but only use the bottom N 1-3 bytes; this would happen e.g. if a user
    // indexes what are actually just short
    // values as a LongPoint:
    public virtual void TestWastedLeadingBytes()
    {
        Random random = Random();
        int numDims = TestUtil.NextInt(random, 1, PointValues.MAX_INDEX_DIMENSIONS);
        int numIndexDims = TestUtil.NextInt(random, 1, numDims);
        int bytesPerDim = PointValues.MAX_NUM_BYTES;
        int bytesUsed = TestUtil.NextInt(random, 1, 3);
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        int numDocs = AtLeast(10000);
        BKDWriter w = new BKDWriter(numDocs + 1, dir, "tmp", new BKDConfig(numDims, numIndexDims, bytesPerDim, 32), 1F, numDocs);
        byte[] tmp = new byte[bytesUsed];
        byte[] buffer = new byte[numDims * bytesPerDim];
        for (int i = 0; i < numDocs; i++)
        {
            for (int dim = 0; dim < numDims; dim++)
            {
                random.NextBytes(tmp);
                Array.Copy(tmp, 0, buffer, dim * bytesPerDim + (bytesPerDim - bytesUsed), tmp.Length);
            }

            w.Add(buffer, i);
        }

        Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT);
        IORunnable finalizer = w.Finish(@out, @out, @out);
        long fp = @out.GetFilePointer();
        finalizer();
        @out.Dispose();
        IndexInput @in = dir.OpenInput("bkd", IOContext.DEFAULT);
        @in.Seek(fp);
        PointValues r = GetPointValues(@in);
        int[] count = new int[1];
        r.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor5(count, numDims, bytesPerDim, numIndexDims));
        AssertEquals(numDocs, count[0]);
        @in.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor5 : Lucene.Index.PointValues.IntersectVisitor
    {
        private int[] count;
        private readonly int numDims;
        private readonly int bytesPerDim;
        private readonly int numIndexDims;

        public AnonymousLuceneIndexPointValuesIntersectVisitor5(int[] count, int numDims, int bytesPerDim, int numIndexDims)
        {
            this.count = count;
            this.numDims = numDims;
            this.bytesPerDim = bytesPerDim;
            this.numIndexDims = numIndexDims;
        }

        public override void Visit(int docID)
        {
            count[0]++;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (Asserts.Enabled && !(packedValue.Length == numDims * bytesPerDim))
                throw new InvalidOperationException("packedValue.length==numDims*bytesPerDim");
            Visit(docID);
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            if (Asserts.Enabled && !(minPacked.Length == numIndexDims * bytesPerDim))
                throw new InvalidOperationException("minPacked.length==numIndexDims*bytesPerDim");
            if (Asserts.Enabled && !(maxPacked.Length == numIndexDims * bytesPerDim))
                throw new InvalidOperationException("maxPacked.length==numIndexDims*bytesPerDim");
            if (Random().NextInt(7) == 1)
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                return Relation.CELL_INSIDE_QUERY;
            }
        }
    }

    public virtual void TestEstimatePointCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // make sure to have multiple leaves
        int numValues = AtLeast(10000);
        int maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 500);
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 4);
        byte[] pointValue = new byte[numBytesPerDim];
        byte[] uniquePointValue = new byte[numBytesPerDim];
        Random().NextBytes(uniquePointValue);
        BKDWriter w = new BKDWriter(numValues, dir, "_temp", new BKDConfig(1, 1, numBytesPerDim, maxPointsInLeafNode), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, numValues);
        for (int i = 0; i < numValues; ++i)
        {
            if (i == numValues / 2)
            {
                w.Add(uniquePointValue, i);
            }
            else
            {
                do
                {
                    Random().NextBytes(pointValue);
                }
                while (DummyArrays.Equals(pointValue, uniquePointValue));
                w.Add(pointValue, i);
            }
        }

        long indexFP;
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
        {
            IORunnable finalizer = w.Finish(@out, @out, @out);
            indexFP = @out.GetFilePointer();
            finalizer();
            w.Dispose();
        }

        IndexInput pointsIn = dir.OpenInput("bkd", IOContext.DEFAULT);
        pointsIn.Seek(indexFP);
        PointValues points = GetPointValues(pointsIn);
        // If all points match, then the point count is numValues
        AssertEquals(numValues, points.EstimatePointCount(new AnonymousLuceneIndexPointValuesIntersectVisitor6()));
        // Return 0 if no points match
        AssertEquals(0, points.EstimatePointCount(new AnonymousLuceneIndexPointValuesIntersectVisitor7()));
        // If only one point matches, then the point count is (actualMaxPointsInLeafNode + 1) / 2
        // in general, or maybe 2x that if the point is a split value
        long pointCount = points.EstimatePointCount(new AnonymousLuceneIndexPointValuesIntersectVisitor8(uniquePointValue, numBytesPerDim));
        long lastNodePointCount = numValues % maxPointsInLeafNode;
        AssertTrue("" + pointCount, pointCount == (maxPointsInLeafNode + 1) / 2 || pointCount == (lastNodePointCount + 1) / 2 || pointCount == 2 * ((maxPointsInLeafNode + 1) / 2) || pointCount == ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2)); // if the point is a split value and one leaf is not fully populated
        pointsIn.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor6 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor7 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor8 : Lucene.Index.PointValues.IntersectVisitor
    {
        private byte[] uniquePointValue;
        private int numBytesPerDim;

        public AnonymousLuceneIndexPointValuesIntersectVisitor8(byte[] uniquePointValue, int numBytesPerDim)
        {
            this.uniquePointValue = uniquePointValue;
            this.numBytesPerDim = numBytesPerDim;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            if (DummyArrays.CompareUnsigned(uniquePointValue, 0, numBytesPerDim, maxPackedValue, 0, numBytesPerDim) > 0 || DummyArrays.CompareUnsigned(uniquePointValue, 0, numBytesPerDim, minPackedValue, 0, numBytesPerDim) < 0)
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            return Relation.CELL_CROSSES_QUERY;
        }
    }

    public virtual void TestTotalPointCountValidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numValues = 10;
        // exceeds totalPointCount
        int numPointsAdded = 50;
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 4);
        byte[] pointValue = new byte[numBytesPerDim];
        Random().NextBytes(pointValue);
        MutablePointTree reader = new AnonymousMutablePointTree(pointValue, numPointsAdded);
        BKDWriter w = new BKDWriter(numValues, dir, "_temp", new BKDConfig(1, 1, numBytesPerDim, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, numValues);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            try
            {
                using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
                {
                    w.WriteField(@out, @out, @out, "test_field_name", reader);
                }
            }
            finally
            {
                w.Dispose();
                dir.Dispose();
            }
        }));
    }

    private sealed class AnonymousMutablePointTree : MutablePointTree
    {
        public override void Swap(int i, int j)
        {
        }

        public override int GetDocID(int i)
        {
            return 0;
        }

        public override void GetValue(int i, BytesRef packedValue)
        {
            packedValue.bytes = pointValue;
        }

        public override byte GetByteAt(int i, int k)
        {
            BytesRef b = new BytesRef();
            GetValue(i, b);
            return b.bytes[b.offset + k];
        }

        public override void Save(int i, int j)
        {
        }

        public override void Restore(int i, int j)
        {
        }

        public override long Size()
        {
            return numPointsAdded;
        }

        public override void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            for (int i = 0; i < numPointsAdded; i++)
            {
                visitor.Visit(0, pointValue);
            }
        }

        private readonly byte[] pointValue;
        private readonly // exceeds totalPointCount
        int numPointsAdded;
        public AnonymousMutablePointTree(byte[] pointValue, // exceeds totalPointCount
        int numPointsAdded)
        {
            this.pointValue = pointValue;
            this.numPointsAdded = numPointsAdded;
        }
    }

    public virtual void TestTooManyPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numValues = 10;
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 4);
        byte[] pointValue = new byte[numBytesPerDim];
        BKDWriter w = new BKDWriter(numValues, dir, "_temp", new BKDConfig(1, 1, numBytesPerDim, 2), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, numValues);
        for (int i = 0; i < numValues; i++)
        {
            Random().NextBytes(pointValue);
            w.Add(pointValue, i);
        }

        Random().NextBytes(pointValue);
        InvalidOperationException ex = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            w.Add(pointValue, numValues);
        }));
        AssertEquals("totalPointCount=10 was passed when we were created, but we just hit 11 values", ex.GetMessage());
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTooManyPoints1D()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numValues = 10;
        int numBytesPerDim = TestUtil.NextInt(Random(), 1, 4);
        byte[][] pointValue = new byte[11][].Init(numBytesPerDim);
        int[] docId = new int[11];
        BKDWriter w = new BKDWriter(numValues + 1, dir, "_temp", new BKDConfig(1, 1, numBytesPerDim, 2), BKDWriter.DEFAULT_MAX_MB_SORT_IN_HEAP, numValues);
        for (int i = 0; i < numValues + 1; i++)
        {
            Random().NextBytes(pointValue[i]);
            docId[i] = i;
        }

        MutablePointTree val = new AnonymousMutablePointTree1(numValues, pointValue, numBytesPerDim, docId);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput("bkd", IOContext.DEFAULT))
        {
            InvalidOperationException ex = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
            {
                w.WriteField(@out, @out, @out, "", val);
            }));
            AssertEquals("totalPointCount=10 was passed when we were created, but we just hit 11 values", ex.GetMessage());
            w.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousMutablePointTree1 : MutablePointTree
    {
        internal readonly byte[][] tmpValues;
        internal readonly int[] tmpDocs;
        public override void GetValue(int i, BytesRef packedValue)
        {
            packedValue.bytes = pointValue[i];
            packedValue.offset = 0;
            packedValue.length = numBytesPerDim;
        }

        public override byte GetByteAt(int i, int k)
        {
            return pointValue[i][k];
        }

        public override int GetDocID(int i)
        {
            return docId[i];
        }

        public override void Swap(int i, int j)
        {
            byte[] temp = pointValue[i];
            pointValue[i] = pointValue[j];
            pointValue[j] = temp;
            int tempDocId = docId[i];
            docId[i] = docId[j];
            docId[j] = tempDocId;
        }

        public override void Save(int i, int j)
        {
            tmpValues[j] = pointValue[i];
            tmpDocs[j] = docId[i];
        }

        public override void Restore(int i, int j)
        {
            Array.Copy(tmpValues, i, pointValue, i, j - i);
            Array.Copy(tmpDocs, i, docId, i, j - i);
        }

        public override long Size()
        {
            return 11;
        }

        public override void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            for (int i = 0; i < Size(); i++)
            {
                visitor.Visit(docId[i], pointValue[i]);
            }
        }

        private readonly int numValues;
        private readonly byte[][] pointValue;
        private readonly int numBytesPerDim;
        private readonly int[] docId;
        public AnonymousMutablePointTree1(int numValues, byte[][] pointValue, int numBytesPerDim, int[] docId)
        {
            this.numValues = numValues;
            this.pointValue = pointValue;
            this.numBytesPerDim = numBytesPerDim;
            this.docId = docId;
            tmpValues = new byte[numValues][];
            tmpDocs = new int[numValues];
        }
    }
}
