using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Internal.Tests;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Tests.Index;
public abstract class BasePointsFormatTestCase : BaseIndexFileFormatTestCase
{
    private static readonly ConcurrentMergeSchedulerAccess CONCURRENT_MERGE_SCHEDULER_ACCESS = TestSecrets.GetConcurrentMergeSchedulerAccess();
    protected override void AddRandomFields(Lucene.Document.Document doc)
    {
        int numValues = Random().NextInt(3);
        for (int i = 0; i < numValues; i++)
        {
            doc.Add(new IntPoint("f", Random().NextInt()));
        }
    }

    public virtual void TestBasic()
    {
        Lucene.Store.Directory dir = GetDirectory(20);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        byte[] point = new byte[4];
        for (int i = 0; i < 20; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericUtils.IntToSortableBytes(i, point, 0);
            doc.Add(new BinaryPoint("dim", point));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        LeafReader sub = GetOnlyLeafReader(r);
        PointValues values = sub.GetPointValues("dim");
        // Simple test: make sure intersect can visit every doc:
        System.BitSet seen = new System.BitSet();
        values.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor(seen));
        AssertEquals(20, seen.Cardinality());
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private System.BitSet seen;

        public AnonymousLuceneIndexPointValuesIntersectVisitor(System.BitSet seen)
        {
            this.seen = seen;
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            seen.Set(docID);
            AssertEquals(docID, NumericUtils.SortableBytesToInt(packedValue, 0));
        }
    }

    public virtual void TestMerge()
    {
        Lucene.Store.Directory dir = GetDirectory(20);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        byte[] point = new byte[4];
        for (int i = 0; i < 20; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericUtils.IntToSortableBytes(i, point, 0);
            doc.Add(new BinaryPoint("dim", point));
            w.AddDocument(doc);
            if (i == 10)
            {
                w.Commit();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        LeafReader sub = GetOnlyLeafReader(r);
        PointValues values = sub.GetPointValues("dim");
        // Simple test: make sure intersect can visit every doc:
        System.BitSet seen = new System.BitSet();
        values.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor1(seen));
        AssertEquals(20, seen.Cardinality());
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : Lucene.Index.PointValues.IntersectVisitor
    {
        private System.BitSet seen;

        public AnonymousLuceneIndexPointValuesIntersectVisitor1(System.BitSet seen)
        {
            this.seen = seen;
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            seen.Set(docID);
            AssertEquals(docID, NumericUtils.SortableBytesToInt(packedValue, 0));
        }
    }

    public virtual void TestAllPointDocsDeletedInSegment()
    {
        Lucene.Store.Directory dir = GetDirectory(20);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        byte[] point = new byte[4];
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            NumericUtils.IntToSortableBytes(i, point, 0);
            doc.Add(new BinaryPoint("dim", point));
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(NewStringField("x", "x", Field.Store.NO));
            w.AddDocument(doc);
        }

        w.AddDocument(new Lucene.Document.Document());
        w.DeleteDocuments(new Term("x", "x"));
        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        w.Dispose();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.NumDocs());
        Bits liveDocs = MultiBits.GetLiveDocs(r);
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            PointValues values = ctx.Reader().GetPointValues("dim");
            NumericDocValues idValues = ctx.Reader().GetNumericDocValues("id");
            if (idValues == null)
            {
                // this is (surprisingly) OK, because if the random IWC flushes all 10 docs before the 11th
                // doc is added, and force merge runs, it
                // will drop the 100% deleted segments, and the "id" field never exists in the final single
                // doc segment
                continue;
            }

            int[] docIDToID = new int[ctx.Reader().MaxDoc()];
            int docID;
            while ((docID = idValues.NextDoc()) != NO_MORE_DOCS)
            {
                docIDToID[docID] = (int)(idValues.LongValue());
            }

            if (values != null)
            {
                System.BitSet seen = new System.BitSet();
                values.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor2(docIDToID, seen, liveDocs));
                AssertEquals(0, seen.Cardinality());
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor2 : Lucene.Index.PointValues.IntersectVisitor
    {
        private int[] docIDToID;
        private System.BitSet seen;
        private Bits liveDocs;

        public AnonymousLuceneIndexPointValuesIntersectVisitor2(int[] docIDToID, System.BitSet seen, Bits liveDocs)
        {
            this.docIDToID = docIDToID;
            this.seen = seen;
            this.liveDocs = liveDocs;
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        public override void Visit(int docID)
        {
            throw new InvalidOperationException();
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (liveDocs[docID])
            {
                seen.Set(docID);
            }

            AssertEquals(docIDToID[docID], NumericUtils.SortableBytesToInt(packedValue, 0));
        }
    }

    /// <summary>
    /// Make sure we close open files, delete temp files, etc., on exception
    /// </summary>
    public virtual void TestWithExceptions()
    {
        int numDocs = AtLeast(1000);
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = TestUtil.NextInt(Random(), 1, Math.Min(numDims, PointValues.MAX_INDEX_DIMENSIONS));
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDims][];
            for (int dim = 0; dim < numDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
        }

        // Keep retrying until we 1) we allow a big enough heap, and 2) we hit a random IOExc from MDW:
        bool done = false;
        while (done == false)
        {
            using (MockDirectoryWrapper dir = NewMockFSDirectory(CreateTempDir()))
            {
                try
                {
                    dir.SetRandomIOExceptionRate(0.05);
                    dir.SetRandomIOExceptionRateOnOpen(0.05);
                    Verify(dir, docValues, null, numDims, numIndexDims, numBytesPerDim, true);
                }
                catch (InvalidOperationException ise)
                {
                    done = HandlePossiblyFakeException(ise);
                }
                //catch (InvalidOperationException ae)
                //{
                //    if (ae.GetMessage() != null && ae.GetMessage().Contains("does not exist; files="))
                //    {
                //        // OK: likely we threw the random IOExc when IW was asserting the commit files exist
                //        done = true;
                //    }
                //    else
                //    {
                //        throw ae;
                //    }
                //}
                catch (ArgumentException iae)
                {
                    // This just means we got a too-small maxMB for the maxPointsInLeafNode; just retry w/
                    // more heap
                    AssertTrue(iae.GetMessage().Contains("either increase maxMBSortInHeap or decrease maxPointsInLeafNode"));
                }
                catch (System.IO.IOException ioe)
                {
                    done = HandlePossiblyFakeException(ioe);
                }
            }
        }
    }

    // TODO: merge w/ BaseIndexFileFormatTestCase.handleFakeIOException
    private bool HandlePossiblyFakeException(Exception e)
    {
        Exception ex = e;
        while (ex != null)
        {
            string message = ex.GetMessage();
            if (message != null && (message.Contains("a random IOException") || message.Contains("background merge hit exception")))
            {
                return true;
            }

            ex = ex.GetCause();
        }

        Rethrow.DoRethrow(e);
        // dead code yet javac disagrees:
        return false;
    }

    public virtual void TestMultiValued()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_DIMENSIONS);
        int numIndexDims = TestUtil.NextInt(Random(), 1, Math.Min(PointValues.MAX_INDEX_DIMENSIONS, numDims));
        int numDocs = TEST_NIGHTLY ? AtLeast(1000) : AtLeast(100);
        List<byte[][]> docValues = new List<byte[][]>();
        IList<int> docIDs = new List<int>();
        for (int docID = 0; docID < numDocs; docID++)
        {
            int numValuesInDoc = TestUtil.NextInt(Random(), 1, 5);
            for (int ord = 0; ord < numValuesInDoc; ord++)
            {
                docIDs.Add(docID);
                byte[][] values = new byte[numDims][];
                for (int dim = 0; dim < numDims; dim++)
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }

                docValues.Add(values);
            }
        }

        byte[][][] docValuesArray = docValues.ToArray<byte[][][]>();
        int[] docIDsArray = new int[docIDs.Count];
        for (int i = 0; i < docIDsArray.Length; i++)
        {
            docIDsArray[i] = docIDs[i];
        }

        Verify(docValuesArray, docIDsArray, numDims, numIndexDims, numBytesPerDim);
    }

    public virtual void TestAllEqual()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            if (docID == 0)
            {
                byte[][] values = new byte[numDims][];
                for (int dim = 0; dim < numDims; dim++)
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

        Verify(docValues, null, numDims, numBytesPerDim);
    }

    public virtual void TestOneDimEqual()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        int theEqualDim = Random().NextInt(numDims);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDims][];
            for (int dim = 0; dim < numDims; dim++)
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

        Verify(docValues, null, numDims, numBytesPerDim);
    }

    // this should trigger run-length compression with lengths that are greater than 255
    public virtual void TestOneDimTwoValues()
    {
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
        int numDocs = AtLeast(1000);
        int theDim = Random().NextInt(numDims);
        byte[] value1 = new byte[numBytesPerDim];
        Random().NextBytes(value1);
        byte[] value2 = new byte[numBytesPerDim];
        Random().NextBytes(value2);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDims][];
            for (int dim = 0; dim < numDims; dim++)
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

        Verify(docValues, null, numDims, numBytesPerDim);
    }

    // Tests on N-dimensional points where each dimension is a BigInteger
    public virtual void TestBigIntNDims()
    {
        int numDocs = AtLeast(200);
        using (Lucene.Store.Directory dir = GetDirectory(numDocs))
        {
            int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
            int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            // We rely on docIDs not changing:
            iwc.SetMergePolicy(NewLogMergePolicy());
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
            BigInteger[][] docs = new BigInteger[numDocs][];
            for (int docID = 0; docID < numDocs; docID++)
            {
                BigInteger[] values = new BigInteger[numDims];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  docID=" + docID);
                }

                byte[][] bytes = new byte[numDims][];
                for (int dim = 0; dim < numDims; dim++)
                {
                    values[dim] = RandomBigInt(numBytesPerDim);
                    bytes[dim] = new byte[numBytesPerDim];
                    NumericUtils.BigIntToSortableBytes(values[dim], numBytesPerDim, bytes[dim], 0);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("    " + dim + " -> " + values[dim]);
                    }
                }

                docs[docID] = values;
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new BinaryPoint("field", bytes));
                w.AddDocument(doc);
            }

            Lucene.Index.DirectoryReader r = w.GetReader();
            w.Dispose();
            int iters = AtLeast(100);
            for (int iter = 0; iter < iters; iter++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: iter=" + iter);
                }

                // Random N dims rect query:
                BigInteger[] queryMin = new BigInteger[numDims];
                BigInteger[] queryMax = new BigInteger[numDims];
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

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  " + dim + "\n    min=" + queryMin[dim] + "\n    max=" + queryMax[dim]);
                    }
                }

                System.BitSet hits = new System.BitSet();
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    PointValues dimValues = ctx.Reader().GetPointValues("field");
                    if (dimValues == null)
                    {
                        continue;
                    }

                    int docBase = ctx.docBase;
                    dimValues.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor3(queryMin, queryMax, docBase, hits, numBytesPerDim, numDims));
                }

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

            r.Dispose();
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor3 : Lucene.Index.PointValues.IntersectVisitor
    {
        private BigInteger[] queryMin;
        private BigInteger[] queryMax;
        private int docBase;
        private System.BitSet hits;
        private int numBytesPerDim;
        private readonly int numDims;

        public AnonymousLuceneIndexPointValuesIntersectVisitor3(BigInteger[] queryMin, BigInteger[] queryMax, int docBase, System.BitSet hits, int numBytesPerDim, int numDims)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
            this.docBase = docBase;
            this.hits = hits;
            this.numBytesPerDim = numBytesPerDim;
            this.numDims = numDims;
        }

        public override void Visit(int docID)
        {
            hits.Set(docBase + docID); // System.out.println("visit docID=" + docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            // System.out.println("visit check docID=" + docID);
            for (int dim = 0; dim < numDims; dim++)
            {
                BigInteger x = NumericUtils.SortableBytesToBigInt(packedValue, dim * numBytesPerDim, numBytesPerDim);
                if (x.CompareTo(queryMin[dim]) < 0 || x.CompareTo(queryMax[dim]) > 0)
                {
                    // System.out.println("  no");
                    return;
                }
            }

            // System.out.println("  yes");
            hits.Set(docBase + docID);
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            bool crosses = false;
            for (int dim = 0; dim < numDims; dim++)
            {
                BigInteger min = NumericUtils.SortableBytesToBigInt(minPacked, dim * numBytesPerDim, numBytesPerDim);
                BigInteger max = NumericUtils.SortableBytesToBigInt(maxPacked, dim * numBytesPerDim, numBytesPerDim);
                if (!(max.CompareTo(min) >= 0))
                    throw new InvalidOperationException("max.CompareTo(min)>=0");
                if (max.CompareTo(queryMin[dim]) < 0 || min.CompareTo(queryMax[dim]) > 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }
                else if (min.CompareTo(queryMin[dim]) < 0 || max.CompareTo(queryMax[dim]) > 0)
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
    }

    public virtual void TestRandomBinaryTiny()
    {
        DoTestRandomBinary(10);
    }

    public virtual void TestRandomBinaryMedium()
    {
        DoTestRandomBinary(200);
    }

    [Nightly]
    public virtual void TestRandomBinaryBig()
    {
        AssumeFalse("too slow with SimpleText", Codec.GetDefault().GetName().Equals("SimpleText"));
        DoTestRandomBinary(200000);
    }

    private void DoTestRandomBinary(int count)
    {
        int numDocs = TestUtil.NextInt(Random(), count, count * 2);
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDataDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
        int numIndexDims = TestUtil.NextInt(Random(), 1, numDataDims);
        byte[][][] docValues = new byte[numDocs][][];
        for (int docID = 0; docID < numDocs; docID++)
        {
            byte[][] values = new byte[numDataDims][];
            for (int dim = 0; dim < numDataDims; dim++)
            {
                values[dim] = new byte[numBytesPerDim];
                // TODO: sometimes test on a "small" volume too, so we test the high density cases, higher
                // chance of boundary, etc. cases:
                Random().NextBytes(values[dim]);
            }

            docValues[docID] = values;
        }

        Verify(docValues, null, numDataDims, numIndexDims, numBytesPerDim);
    }

    private void Verify(byte[][][] docValues, int[] docIDs, int numDims, int numBytesPerDim)
    {
        Verify(docValues, docIDs, numDims, numDims, numBytesPerDim);
    }

    /// <summary>
    /// docIDs can be null, for the single valued case, else it maps value to docID, but all values for
    /// one doc must be adjacent
    /// </summary>
    private void Verify(byte[][][] docValues, int[] docIDs, int numDataDims, int numIndexDims, int numBytesPerDim)
    {
        using (Lucene.Store.Directory dir = GetDirectory(docValues.Length))
        {
            while (true)
            {
                try
                {
                    Verify(dir, docValues, docIDs, numDataDims, numIndexDims, numBytesPerDim, false);
                    return;
                }
                catch (ArgumentException iae)
                {
                    iae.PrintStackTrace();
                    // This just means we got a too-small maxMB for the maxPointsInLeafNode; just retry
                    AssertTrue(iae.GetMessage().Contains("either increase maxMBSortInHeap or decrease maxPointsInLeafNode"));
                }
            }
        }
    }

    private byte[] FlattenBinaryPoint(byte[][] value, int numDataDims, int numBytesPerDim)
    {
        byte[] result = new byte[value.Length * numBytesPerDim];
        for (int d = 0; d < numDataDims; ++d)
        {
            Array.Copy(value[d], 0, result, d * numBytesPerDim, numBytesPerDim);
        }

        return result;
    }

    /// <summary>
    /// test selective indexing
    /// </summary>
    private void Verify(Lucene.Store.Directory dir, byte[][][] docValues, int[] ids, int numDims, int numIndexDims, int numBytesPerDim, bool expectExceptions)
    {
        int numValues = docValues.Length;
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numValues=" + numValues + " numDims=" + numDims + " numIndexDims=" + numIndexDims + " numBytesPerDim=" + numBytesPerDim);
        }

        // RandomIndexWriter is too slow:
        bool useRealWriter = docValues.Length > 10000;
        Lucene.Index.IndexWriterConfig iwc;
        if (useRealWriter)
        {
            iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        }
        else
        {
            iwc = NewIndexWriterConfig();
        }

        if (expectExceptions)
        {
            MergeScheduler ms = iwc.GetMergeScheduler();
            if (ms is ConcurrentMergeScheduler)
            {
                CONCURRENT_MERGE_SCHEDULER_ACCESS((ConcurrentMergeScheduler)(ms));
            }
        }

        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Index.DirectoryReader r = null;
        // Compute actual min/max values:
        byte[][] expectedMinValues = new byte[numDims][];
        byte[][] expectedMaxValues = new byte[numDims][];
        for (int ord = 0; ord < docValues.Length; ord++)
        {
            for (int dim = 0; dim < numDims; dim++)
            {
                if (ord == 0)
                {
                    expectedMinValues[dim] = new byte[numBytesPerDim];
                    Array.Copy(docValues[ord][dim], 0, expectedMinValues[dim], 0, numBytesPerDim);
                    expectedMaxValues[dim] = new byte[numBytesPerDim];
                    Array.Copy(docValues[ord][dim], 0, expectedMaxValues[dim], 0, numBytesPerDim);
                }
                else
                {
                    // TODO: it's cheating that we use StringHelper.compare for "truth": what if it's buggy?
                    if (DummyArrays.CompareUnsigned(docValues[ord][dim], 0, numBytesPerDim, expectedMinValues[dim], 0, numBytesPerDim) < 0)
                    {
                        Array.Copy(docValues[ord][dim], 0, expectedMinValues[dim], 0, numBytesPerDim);
                    }

                    if (DummyArrays.CompareUnsigned(docValues[ord][dim], 0, numBytesPerDim, expectedMaxValues[dim], 0, numBytesPerDim) > 0)
                    {
                        Array.Copy(docValues[ord][dim], 0, expectedMaxValues[dim], 0, numBytesPerDim);
                    }
                }
            }
        }

        // 20% of the time we add into a separate directory, then at some point use
        // addIndexes to bring the indexed point values to the main directory:
        Lucene.Store.Directory saveDir;
        RandomIndexWriter saveW;
        int addIndexesAt;
        if (Random().NextInt(5) == 1)
        {
            saveDir = dir;
            saveW = w;
            dir = GetDirectory(numValues);
            if (useRealWriter)
            {
                iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            }
            else
            {
                iwc = NewIndexWriterConfig();
            }

            if (expectExceptions)
            {
                MergeScheduler ms = iwc.GetMergeScheduler();
                if (ms is ConcurrentMergeScheduler)
                {
                    CONCURRENT_MERGE_SCHEDULER_ACCESS((ConcurrentMergeScheduler)(ms));
                }
            }

            w = new RandomIndexWriter(Random(), dir, iwc);
            addIndexesAt = TestUtil.NextInt(Random(), 1, numValues - 1);
        }
        else
        {
            saveW = null;
            saveDir = null;
            addIndexesAt = 0;
        }

        try
        {
            FieldType fieldType = new FieldType();
            fieldType.SetDimensions(numDims, numIndexDims, numBytesPerDim);
            fieldType.Freeze();
            Lucene.Document.Document doc = null;
            int lastID = -1;
            for (int ord = 0; ord < numValues; ord++)
            {
                int id;
                if (ids == null)
                {
                    id = ord;
                }
                else
                {
                    id = ids[ord];
                }

                if (id != lastID)
                {
                    if (doc != null)
                    {
                        if (useRealWriter)
                        {
                            w.w.AddDocument(doc);
                        }
                        else
                        {
                            w.AddDocument(doc);
                        }
                    }

                    doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("id", id));
                }

                // pack the binary point
                byte[] val = FlattenBinaryPoint(docValues[ord], numDims, numBytesPerDim);
                doc.Add(new BinaryPoint("field", val, fieldType));
                lastID = id;
                if (Random().NextInt(30) == 17)
                {
                    // randomly index some documents without this field
                    if (useRealWriter)
                    {
                        w.w.AddDocument(new Lucene.Document.Document());
                    }
                    else
                    {
                        w.AddDocument(new Lucene.Document.Document());
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("add empty doc");
                    }
                }

                if (Random().NextInt(30) == 17)
                {
                    // randomly index some documents with this field, but we will delete them:
                    Lucene.Document.Document xdoc = new Lucene.Document.Document();
                    val = FlattenBinaryPoint(docValues[ord], numDims, numBytesPerDim);
                    xdoc.Add(new BinaryPoint("field", val, fieldType));
                    xdoc.Add(new StringField("nukeme", "yes", Field.Store.NO));
                    if (useRealWriter)
                    {
                        w.w.AddDocument(xdoc);
                    }
                    else
                    {
                        w.AddDocument(xdoc);
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("add doc doc-to-delete");
                    }

                    if (Random().NextInt(5) == 1)
                    {
                        if (useRealWriter)
                        {
                            w.w.DeleteDocuments(new Term("nukeme", "yes"));
                        }
                        else
                        {
                            w.DeleteDocuments(new Term("nukeme", "yes"));
                        }
                    }
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("  ord=" + ord + " id=" + id);
                    for (int dim = 0; dim < numDims; dim++)
                    {
                        DummySystem.@out.Println("    dim=" + dim + " value=" + new BytesRef(docValues[ord][dim]));
                    }
                }

                if (saveW != null && ord >= addIndexesAt)
                {
                    SwitchIndex(w, dir, saveW);
                    w = saveW;
                    dir = saveDir;
                    saveW = null;
                    saveDir = null;
                }
            }

            w.AddDocument(doc);
            w.DeleteDocuments(new Term("nukeme", "yes"));
            if (Random().NextBoolean())
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: now force merge");
                }

                w.ForceMerge(1);
            }

            r = w.GetReader();
            w.Dispose();
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: reader=" + r);
            }

            NumericDocValues idValues = MultiDocValues.GetNumericValues(r, "id");
            int[] docIDToID = new int[r.MaxDoc()];
            {
                int docID;
                while ((docID = idValues.NextDoc()) != NO_MORE_DOCS)
                {
                    docIDToID[docID] = (int)(idValues.LongValue());
                }
            }

            Bits liveDocs = MultiBits.GetLiveDocs(r);
            // Verify min/max values are correct:
            byte[] minValues = new byte[numIndexDims * numBytesPerDim];
            DummyArrays.Fill(minValues, (byte)(0xff));
            byte[] maxValues = new byte[numIndexDims * numBytesPerDim];
            foreach (LeafReaderContext ctx in r.Leaves())
            {
                PointValues dimValues = ctx.Reader().GetPointValues("field");
                if (dimValues == null)
                {
                    continue;
                }

                AssertSize(dimValues.GetPointTree());
                byte[] leafMinValues = dimValues.GetMinPackedValue();
                byte[] leafMaxValues = dimValues.GetMaxPackedValue();
                for (int dim = 0; dim < numIndexDims; dim++)
                {
                    if (DummyArrays.CompareUnsigned(leafMinValues, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, minValues, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim) < 0)
                    {
                        Array.Copy(leafMinValues, dim * numBytesPerDim, minValues, dim * numBytesPerDim, numBytesPerDim);
                    }

                    if (DummyArrays.CompareUnsigned(leafMaxValues, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, maxValues, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim) > 0)
                    {
                        Array.Copy(leafMaxValues, dim * numBytesPerDim, maxValues, dim * numBytesPerDim, numBytesPerDim);
                    }
                }
            }

            byte[] scratch = new byte[numBytesPerDim];
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                Array.Copy(minValues, dim * numBytesPerDim, scratch, 0, numBytesPerDim);
                // System.out.println("dim=" + dim + " expectedMin=" + new BytesRef(expectedMinValues[dim])
                // + " min=" + new BytesRef(scratch));
                AssertTrue(DummyArrays.Equals(expectedMinValues[dim], scratch));
                Array.Copy(maxValues, dim * numBytesPerDim, scratch, 0, numBytesPerDim);
                // System.out.println("dim=" + dim + " expectedMax=" + new BytesRef(expectedMaxValues[dim])
                // + " max=" + new BytesRef(scratch));
                AssertTrue(DummyArrays.Equals(expectedMaxValues[dim], scratch));
            }

            int iters = AtLeast(100);
            for (int iter = 0; iter < iters; iter++)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: iter=" + iter);
                }

                // Random N dims rect query:
                byte[][] queryMin = new byte[numIndexDims][];
                byte[][] queryMax = new byte[numIndexDims][];
                for (int dim = 0; dim < numIndexDims; dim++)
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

                if (VERBOSE)
                {
                    for (int dim = 0; dim < numIndexDims; dim++)
                    {
                        DummySystem.@out.Println("  dim=" + dim + "\n    queryMin=" + new BytesRef(queryMin[dim]) + "\n    queryMax=" + new BytesRef(queryMax[dim]));
                    }
                }

                System.BitSet hits = new System.BitSet();
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    PointValues dimValues = ctx.Reader().GetPointValues("field");
                    if (dimValues == null)
                    {
                        continue;
                    }

                    int docBase = ctx.docBase;
                    dimValues.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor4(numBytesPerDim, queryMin, liveDocs, docBase, hits, docIDToID, queryMax, numIndexDims));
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
                        int id;
                        if (ids == null)
                        {
                            id = ord;
                        }
                        else
                        {
                            id = ids[ord];
                        }

                        expected.Set(id);
                    }
                }

                int limit = Math.Max(expected.Count(), hits.Count());
                int failCount = 0;
                int successCount = 0;
                for (int id = 0; id < limit; id++)
                {
                    if (expected[id] != hits[id])
                    {
                        DummySystem.@out.Println("FAIL: id=" + id);
                        failCount++;
                    }
                    else
                    {
                        successCount++;
                    }
                }

                if (failCount != 0)
                {
                    for (int docID = 0; docID < r.MaxDoc(); docID++)
                    {
                        DummySystem.@out.Println("  docID=" + docID + " id=" + docIDToID[docID]);
                    }

                    Fail(failCount + " docs failed; " + successCount + " docs succeeded");
                }
            }
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(r, w, saveW, saveDir == null ? null : dir);
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor4 : PointValues.IntersectVisitor
    {
        private int numBytesPerDim;
        private byte[][] queryMin;
        private readonly Bits liveDocs;
        private readonly int docBase;
        private readonly System.BitSet hits;
        private readonly int[] docIDToID;
        private readonly byte[][] queryMax;
        private readonly int numIndexDims;

        public AnonymousLuceneIndexPointValuesIntersectVisitor4(int numBytesPerDim, byte[][] queryMin, Bits liveDocs, int docBase, System.BitSet hits, int[] docIDToID, byte[][] queryMax, int numIndexDims)
        {
            this.numBytesPerDim = numBytesPerDim;
            this.queryMin = queryMin;
            this.liveDocs = liveDocs;
            this.docBase = docBase;
            this.hits = hits;
            this.docIDToID = docIDToID;
            this.queryMax = queryMax;
            this.numIndexDims = numIndexDims;
        }

        public override void Visit(int docID)
        {
            if (liveDocs == null || liveDocs[docBase + docID])
            {
                hits.Set(docIDToID[docBase + docID]);
            } // System.out.println("visit docID=" + docID);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (liveDocs != null && liveDocs[docBase + docID] == false)
            {
                return;
            }

            for (int dim = 0; dim < numIndexDims; dim++)
            {
                // System.out.println("  dim=" + dim + " value=" + new BytesRef(packedValue,
                // dim*numBytesPerDim, numBytesPerDim));
                if (DummyArrays.CompareUnsigned(packedValue, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMin[dim], 0, numBytesPerDim) < 0 || DummyArrays.CompareUnsigned(packedValue, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMax[dim], 0, numBytesPerDim) > 0)
                {
                    // System.out.println("  no");
                    return;
                }
            }

            // System.out.println("  yes");
            hits.Set(docIDToID[docBase + docID]);
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPacked, byte[] maxPacked)
        {
            bool crosses = false;
            // System.out.println("compare");
            for (int dim = 0; dim < numIndexDims; dim++)
            {
                if (DummyArrays.CompareUnsigned(maxPacked, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMin[dim], 0, numBytesPerDim) < 0 || DummyArrays.CompareUnsigned(minPacked, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMax[dim], 0, numBytesPerDim) > 0)
                {
                    // System.out.println("  query_outside_cell");
                    return Relation.CELL_OUTSIDE_QUERY;
                }
                else if (DummyArrays.CompareUnsigned(minPacked, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMin[dim], 0, numBytesPerDim) < 0 || DummyArrays.CompareUnsigned(maxPacked, dim * numBytesPerDim, dim * numBytesPerDim + numBytesPerDim, queryMax[dim], 0, numBytesPerDim) > 0)
                {
                    crosses = true;
                }
            }

            if (crosses)
            {
                // System.out.println("  query_crosses_cell");
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                // System.out.println("  cell_inside_query");
                return Relation.CELL_INSIDE_QUERY;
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
        Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor5(visitDocIDSize, visitDocValuesSize);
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

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor5 : Lucene.Index.PointValues.IntersectVisitor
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
        public AnonymousLuceneIndexPointValuesIntersectVisitor5(long[] visitDocIDSize, long[] visitDocValuesSize)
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

    public virtual void TestAddIndexes()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir1);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int1", 17));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int2", 42));
        w.AddDocument(doc);
        w.Dispose();
        // Different field number assignments:
        Lucene.Store.Directory dir2 = NewDirectory();
        w = new RandomIndexWriter(Random(), dir2);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int2", 42));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int1", 17));
        w.AddDocument(doc);
        w.Dispose();
        Lucene.Store.Directory dir = NewDirectory();
        w = new RandomIndexWriter(Random(), dir);
        w.AddIndexes(new Lucene.Store.Directory[] { dir1, dir2 });
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(2, s.Count(IntPoint.NewExactQuery("int1", 17)));
        AssertEquals(2, s.Count(IntPoint.NewExactQuery("int2", 42)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    private void SwitchIndex(RandomIndexWriter w, Lucene.Store.Directory dir, RandomIndexWriter saveW)
    {
        if (Random().NextBoolean())
        {
            // Add via readers:
            using (Lucene.Index.DirectoryReader r = w.GetReader())
            {
                if (Random().NextBoolean())
                {
                    // Add via CodecReaders:
                    IList<CodecReader> subs = new List<CodecReader>();
                    foreach (LeafReaderContext context in r.Leaves())
                    {
                        subs.Add((CodecReader)(context.Reader()));
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: now use addIndexes(CodecReader[]) to switch writers");
                    }

                    saveW.AddIndexes(subs.ToArray<CodecReader[]>());
                }
                else
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: now use TestUtil.addIndexesSlowly(DirectoryReader[]) to switch writers");
                    }

                    TestUtil.AddIndexesSlowly(saveW.w, r);
                }
            }
        }
        else
        {
            // Add via directory:
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: now use addIndexes(Directory[]) to switch writers");
            }

            w.Dispose();
            saveW.AddIndexes(new Lucene.Store.Directory[] { dir });
        }

        w.Dispose();
        dir.Dispose();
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

        // dir = FSDirectory.open(createTempDir());
        return dir;
    }

    protected override bool MergeIsStable()
    {
        // suppress this test from base class: merges for BKD trees are not stable because the tree
        // created by merge will have a different
        // structure than the tree created by adding points separately
        return false;
    }

    // LUCENE-7491
    public virtual void TestMergeMissing()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        iwc.SetMaxBufferedDocs(2);
        for (int i = 0; i < 2; i++)
        {
            Lucene.Document.Document subdoc = new Lucene.Document.Document();
            subdoc.Add(new IntPoint("int", i));
            w.AddDocument(subdoc);
        }

        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("id", 0));
        w.AddDocument(doc);
        // now we write another segment where the id field does have points:
        w.ForceMerge(1);
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestDocCountEdgeCases()
    {
        Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor6();
        PointValues values = GetPointValues(long.MaxValue, 1, long.MaxValue);
        long docs = values.EstimateDocCount(visitor);
        AssertEquals(1, docs);
        values = GetPointValues(long.MaxValue, 1, 1);
        docs = values.EstimateDocCount(visitor);
        AssertEquals(1, docs);
        values = GetPointValues(long.MaxValue, int.MaxValue, long.MaxValue);
        docs = values.EstimateDocCount(visitor);
        AssertEquals(int.MaxValue, docs);
        values = GetPointValues(long.MaxValue, int.MaxValue, long.MaxValue / 2);
        docs = values.EstimateDocCount(visitor);
        AssertEquals(int.MaxValue, docs);
        values = GetPointValues(long.MaxValue, int.MaxValue, 1);
        docs = values.EstimateDocCount(visitor);
        AssertEquals(1, docs);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor6 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
        }

        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    public virtual void TestRandomDocCount()
    {
        for (int i = 0; i < 100; i++)
        {
            long size = TestUtil.NextLong(Random(), 1, long.MaxValue);
            int maxDoc = (size > int.MaxValue) ? int.MaxValue : checked((int)size);
            int docCount = TestUtil.NextInt(Random(), 1, maxDoc);
            long estimatedPointCount = TestUtil.NextLong(Random(), 0, size);
            PointValues values = GetPointValues(size, docCount, estimatedPointCount);
            long docs = values.EstimateDocCount(new AnonymousLuceneIndexPointValuesIntersectVisitor7());
            AssertTrue(docs <= estimatedPointCount);
            AssertTrue(docs <= maxDoc);
            AssertTrue(docs >= estimatedPointCount / (size / docCount));
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor7 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
        }

        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private PointValues GetPointValues(long size, int docCount, long estimatedPointCount)
    {
        return new AnonymousPointValues(size, docCount, estimatedPointCount);
    }

    private sealed class AnonymousLuceneIndexPointValuesPointTree : Lucene.Index.PointValues.PointTree
    {
        private long estimatedPointCount;

        public AnonymousLuceneIndexPointValuesPointTree(long estimatedPointCount)
        {
            this.estimatedPointCount = estimatedPointCount;
        }

        public Lucene.Index.PointValues.PointTree Clone()
        {
            throw new NotSupportedException();
        }

        public bool MoveToChild()
        {
            return false;
        }

        public bool MoveToSibling()
        {
            return false;
        }

        public bool MoveToParent()
        {
            return false;
        }

        public byte[] GetMinPackedValue()
        {
            return new byte[0];
        }

        public byte[] GetMaxPackedValue()
        {
            return new byte[0];
        }

        public long Size()
        {
            return estimatedPointCount;
        }

        public void VisitDocIDs(Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }

        public void VisitDocValues(Lucene.Index.PointValues.IntersectVisitor visitor)
        {
            throw new NotSupportedException();
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private sealed class AnonymousPointValues : PointValues
    {
        public override Lucene.Index.PointValues.PointTree GetPointTree()
        {
            return new AnonymousLuceneIndexPointValuesPointTree(estimatedPointCount);
        }

        public override byte[] GetMinPackedValue()
        {
            throw new NotSupportedException();
        }

        public override byte[] GetMaxPackedValue()
        {
            throw new NotSupportedException();
        }

        public override int GetNumDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetNumIndexDimensions()
        {
            throw new NotSupportedException();
        }

        public override int GetBytesPerDimension()
        {
            throw new NotSupportedException();
        }

        public override long Size()
        {
            return size;
        }

        public override int GetDocCount()
        {
            return docCount;
        }

        private readonly long size;
        private readonly int docCount;
        private readonly long estimatedPointCount;

        public AnonymousPointValues(long size, int docCount, long estimatedPointCount)
        {
            this.size = size;
            this.docCount = docCount;
            this.estimatedPointCount = estimatedPointCount;
        }
    }

    public virtual void TestMismatchedFields()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("f", 1L));
        doc.Add(new LongPoint("g", 42L, 43L));
        w1.AddDocument(doc);
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w1);
        w1.Dispose();
        w2.AddIndexes(new MismatchedCodecReader((CodecReader)(GetOnlyLeafReader(reader)), Random()));
        reader.Dispose();
        w2.ForceMerge(1);
        reader = DirectoryReader.Open(w2);
        w2.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        AssertEquals(2, leafReader.MaxDoc());
        PointValues fPoints = leafReader.GetPointValues("f");
        AssertEquals(2, fPoints.Size());
        fPoints.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor8());
        PointValues gPoints = leafReader.GetPointValues("g");
        AssertEquals(2, fPoints.Size());
        gPoints.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor9());
        IOUtils.Dispose(reader, w2, dir1, dir2);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor8 : Lucene.Index.PointValues.IntersectVisitor
    {
        internal int expectedDoc = 0;
        public override void Visit(int docID, byte[] packedValue)
        {
            AssertEquals(LongPoint.Pack(1L), new BytesRef(packedValue));
            AssertEquals(expectedDoc++, docID);
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor9 : Lucene.Index.PointValues.IntersectVisitor
    {
        internal int expectedDoc = 0;
        public override void Visit(int docID, byte[] packedValue)
        {
            AssertEquals(LongPoint.Pack(42L, 43L), new BytesRef(packedValue));
            AssertEquals(expectedDoc++, docID);
        }

        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_CROSSES_QUERY;
        }
    }
}
