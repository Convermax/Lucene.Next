using Lucene.Codecs;
using Lucene.Codecs.Lucene90;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Bkd;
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

namespace Lucene.Search;
[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestPointQueries : LuceneTestCase
{
    // Controls what range of values we randomly generate, so we sometimes test narrow ranges:
    internal static long valueMid;
    internal static int valueRange;
    public TestPointQueries()
    {
        if (Random().NextBoolean())
        {
            valueMid = Random().NextLong();
            if (Random().NextBoolean())
            {
                // Wide range
                valueRange = TestUtil.NextInt(Random(), 1, int.MaxValue);
            }
            else
            {
                // Narrow range
                valueRange = TestUtil.NextInt(Random(), 1, 100000);
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: will generate long values " + valueMid + " +/- " + valueRange);
            }
        }
        else
        {
            // All longs
            valueRange = 0;
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: will generate all long values");
            }
        }
    }

    public virtual void TestBasicInts()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("point", -7));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("point", 0));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("point", 3));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(IntPoint.NewRangeQuery("point", -8, 1)));
        AssertEquals(3, s.Count(IntPoint.NewRangeQuery("point", -7, 3)));
        AssertEquals(1, s.Count(IntPoint.NewExactQuery("point", -7)));
        AssertEquals(0, s.Count(IntPoint.NewExactQuery("point", -6)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicFloats()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", -7.0F));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", 0.0F));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", 3.0F));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", -8.0F, 1.0F)));
        AssertEquals(3, s.Count(FloatPoint.NewRangeQuery("point", -7.0F, 3.0F)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", -7.0F)));
        AssertEquals(0, s.Count(FloatPoint.NewExactQuery("point", -6.0F)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicLongs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("point", -7));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("point", 0));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("point", 3));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(LongPoint.NewRangeQuery("point", -8L, 1L)));
        AssertEquals(3, s.Count(LongPoint.NewRangeQuery("point", -7L, 3L)));
        AssertEquals(1, s.Count(LongPoint.NewExactQuery("point", -7L)));
        AssertEquals(0, s.Count(LongPoint.NewExactQuery("point", -6L)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicDoubles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", -7.0));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", 0.0));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", 3.0));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", -8.0, 1.0)));
        AssertEquals(3, s.Count(DoublePoint.NewRangeQuery("point", -7.0, 3.0)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", -7.0)));
        AssertEquals(0, s.Count(DoublePoint.NewExactQuery("point", -6.0)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrazyDoubles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", double.NegativeInfinity));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", -0.0D));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", +0.0D));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", double.Epsilon));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", double.MaxValue));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", double.PositiveInfinity));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("point", double.NaN));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        // exact queries
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", double.NegativeInfinity)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", -0.0D)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", +0.0D)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", double.Epsilon)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", double.MaxValue)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", double.PositiveInfinity)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("point", double.NaN)));
        // set query
        double[] set = new double[]
        {
            double.MaxValue,
            double.NaN,
            +0.0D,
            double.NegativeInfinity,
            double.Epsilon,
            -0.0D,
            double.PositiveInfinity
        };
        AssertEquals(7, s.Count(DoublePoint.NewSetQuery("point", set)));
        // ranges
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", double.NegativeInfinity, -0.0D)));
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", -0.0D, 0.0D)));
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", 0.0D, double.Epsilon)));
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", double.Epsilon, double.MaxValue)));
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", double.MaxValue, double.PositiveInfinity)));
        AssertEquals(2, s.Count(DoublePoint.NewRangeQuery("point", double.PositiveInfinity, double.NaN)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrazyFloats()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", float.NegativeInfinity));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", -0.0F));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", +0.0F));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", float.Epsilon));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", float.MaxValue));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", float.PositiveInfinity));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("point", float.NaN));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        // exact queries
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", float.NegativeInfinity)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", -0.0F)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", +0.0F)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", float.Epsilon)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", float.MaxValue)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", float.PositiveInfinity)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("point", float.NaN)));
        // set query
        float[] set = new float[]
        {
            float.MaxValue,
            float.NaN,
            +0.0F,
            float.NegativeInfinity,
            float.Epsilon,
            -0.0F,
            float.PositiveInfinity
        };
        AssertEquals(7, s.Count(FloatPoint.NewSetQuery("point", set)));
        // ranges
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", float.NegativeInfinity, -0.0F)));
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", -0.0F, 0.0F)));
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", 0.0F, float.Epsilon)));
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", float.Epsilon, float.MaxValue)));
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", float.MaxValue, float.PositiveInfinity)));
        AssertEquals(2, s.Count(FloatPoint.NewRangeQuery("point", float.PositiveInfinity, float.NaN)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestAllEqual()
    {
        int numValues = AtLeast(1000);
        long value = RandomValue();
        long[] values = new long[numValues];
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: use same value=" + value);
        }

        DummyArrays.Fill(values, value);
        VerifyLongs(values, null);
    }

    public virtual void TestRandomLongsTiny()
    {
        // Make sure single-leaf-node case is OK:
        DoTestRandomLongs(10);
    }

    public virtual void TestRandomLongsMedium()
    {
        DoTestRandomLongs(1000);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRandomLongsBig()
    {
        DoTestRandomLongs(20000);
    }

    private void DoTestRandomLongs(int count)
    {
        int numValues = TestUtil.NextInt(Random(), count, count * 2);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numValues=" + numValues);
        }

        long[] values = new long[numValues];
        int[] ids = new int[numValues];
        bool singleValued = Random().NextBoolean();
        int sameValuePct = Random().NextInt(100);
        int id = 0;
        for (int ord = 0; ord < numValues; ord++)
        {
            if (ord > 0 && Random().NextInt(100) < sameValuePct)
            {
                // Identical to old value
                values[ord] = values[Random().NextInt(ord)];
            }
            else
            {
                values[ord] = RandomValue();
            }

            ids[ord] = id;
            if (singleValued || Random().NextInt(2) == 1)
            {
                id++;
            }
        }

        VerifyLongs(values, ids);
    }

    public virtual void TestLongEncode()
    {
        for (int i = 0; i < 10000; i++)
        {
            long v = Random().NextLong();
            byte[] tmp = new byte[8];
            NumericUtils.LongToSortableBytes(v, tmp, 0);
            long v2 = NumericUtils.SortableBytesToLong(tmp, 0);
            AssertEquals("got bytes=" + DummyArrays.ToString(tmp), v, v2);
        }
    }

    // verify for long values
    private static void VerifyLongs(long[] values, int[] ids)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < values.Length / 100)
        {
            iwc.SetMaxBufferedDocs(values.Length / 100);
        }

        iwc.SetCodec(GetCodec());
        Lucene.Store.Directory dir;
        if (values.Length > 100000)
        {
            dir = NewMaybeVirusCheckingFSDirectory(CreateTempDir("TestRangeTree"));
        }
        else
        {
            dir = NewMaybeVirusCheckingDirectory();
        }

        /*
         The point range query chooses only considers using an inverse BKD visitor if
         there is exactly one value per document. If any document misses a value that
         code is not exercised. Using a nextBoolean() here increases the likelihood
         that there is no missing values, making the test more likely to test that code.
         */
        int missingPct = Random().NextBoolean() ? 0 : Random().NextInt(100);
        int deletedPct = Random().NextInt(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("  missingPct=" + missingPct);
            DummySystem.@out.Println("  deletedPct=" + deletedPct);
        }

        System.BitSet missing = new System.BitSet();
        System.BitSet deleted = new System.BitSet();
        Lucene.Document.Document doc = null;
        int lastID = -1;
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int ord = 0; ord < values.Length; ord++)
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
                if (Random().NextInt(100) < missingPct)
                {
                    missing.Set(id);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  missing id=" + id);
                    }
                }

                if (doc != null)
                {
                    w.AddDocument(doc);
                    if (Random().NextInt(100) < deletedPct)
                    {
                        int idToDelete = Random().NextInt(id);
                        w.DeleteDocuments(new Term("id", "" + idToDelete));
                        deleted.Set(idToDelete);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  delete id=" + idToDelete);
                        }
                    }
                }

                doc = new Lucene.Document.Document();
                doc.Add(NewStringField("id", "" + id, Field.Store.NO));
                doc.Add(new NumericDocValuesField("id", id));
                lastID = id;
            }

            if (missing[id] == false)
            {
                doc.Add(new LongPoint("sn_value", values[id]));
                byte[] bytes = new byte[8];
                NumericUtils.LongToSortableBytes(values[id], bytes, 0);
                doc.Add(new BinaryPoint("ss_value", bytes));
            }
        }

        w.AddDocument(doc);
        if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("  forceMerge(1)");
            }

            w.ForceMerge(1);
        }

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: use " + numThreads + " query threads; searcher=" + s);
        }

        IList<ThreadWrapper> threads = new List<ThreadWrapper>();
        int iters = AtLeast(100);
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean failed = new AtomicBoolean();
        for (int i = 0; i < numThreads; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper(failed, startingGun, iters, s, r, missing, deleted, values);
            thread.SetName("T" + i);
            thread.Start();
            threads.Add(thread);
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                _run();
            }
            catch (Exception e)
            {
                failed.Set(true);
                throw new Exception(nameof(Exception), e);
            }
        }

        private void _run()
        {
            startingGun.Await();
            for (int iter = 0; iter < iters && failed.Get() == false; iter++)
            {
                long lower = RandomValue();
                long upper = RandomValue();
                if (upper < lower)
                {
                    long x = lower;
                    lower = upper;
                    upper = x;
                }

                Query query;
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\n" + Thread.CurrentThread.GetName() + ": TEST: iter=" + iter + " value=" + lower + " TO " + upper);
                    byte[] tmp = new byte[8];
                    NumericUtils.LongToSortableBytes(lower, tmp, 0);
                    DummySystem.@out.Println("  lower bytes=" + DummyArrays.ToString(tmp));
                    NumericUtils.LongToSortableBytes(upper, tmp, 0);
                    DummySystem.@out.Println("  upper bytes=" + DummyArrays.ToString(tmp));
                }

                if (Random().NextBoolean())
                {
                    query = LongPoint.NewRangeQuery("sn_value", lower, upper);
                }
                else
                {
                    byte[] lowerBytes = new byte[8];
                    NumericUtils.LongToSortableBytes(lower, lowerBytes, 0);
                    byte[] upperBytes = new byte[8];
                    NumericUtils.LongToSortableBytes(upper, upperBytes, 0);
                    query = BinaryPoint.NewRangeQuery("ss_value", lowerBytes, upperBytes);
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ":  using query: " + query);
                }

                FixedBitSet hits = s.Search(query, FixedBitSetCollector.CreateManager(r.MaxDoc()));
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ":  hitCount: " + hits.Cardinality());
                }

                NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
                for (int docID = 0; docID < r.MaxDoc(); docID++)
                {
                    AssertEquals(docID, docIDToID.NextDoc());
                    int id = (int)(docIDToID.LongValue());
                    bool expected = missing[id] == false && deleted[id] == false && values[id] >= lower && values[id] <= upper;
                    if (hits[docID] != expected)
                    {
                        // We do exact quantized comparison so the bbox query should never disagree:
                        Fail(Thread.CurrentThread.GetName() + ": iter=" + iter + " id=" + id + " docID=" + docID + " value=" + values[id] + " (range: " + lower + " TO " + upper + ") expected " + expected + " but got: " + hits[docID] + " deleted?=" + deleted[id] + " query=" + query);
                    }
                }
            }
        }

        private readonly AtomicBoolean failed;
        private readonly CountDownLatch startingGun;
        private readonly int iters;
        private readonly IndexSearcher s;
        private readonly IndexReader r;
        private readonly System.BitSet missing;
        private readonly System.BitSet deleted;
        private readonly long[] values;
        public AnonymousThreadWrapper(AtomicBoolean failed, CountDownLatch startingGun, int iters, IndexSearcher s, IndexReader r, System.BitSet missing, System.BitSet deleted, long[] values)
        {
            this.failed = failed;
            this.startingGun = startingGun;
            this.iters = iters;
            this.s = s;
            this.r = r;
            this.missing = missing;
            this.deleted = deleted;
            this.values = values;
        }
    }

    public virtual void TestRandomBinaryTiny()
    {
        DoTestRandomBinary(10);
    }

    public virtual void TestRandomBinaryMedium()
    {
        DoTestRandomBinary(1000);
    }

    private void DoTestRandomBinary(int count)
    {
        int numValues = TestUtil.NextInt(Random(), count, count * 2);
        int numBytesPerDim = TestUtil.NextInt(Random(), 2, PointValues.MAX_NUM_BYTES);
        int numDims = TestUtil.NextInt(Random(), 1, PointValues.MAX_INDEX_DIMENSIONS);
        int sameValuePct = Random().NextInt(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: sameValuePct=" + sameValuePct);
        }

        byte[][][] docValues = new byte[numValues][][];
        bool singleValued = Random().NextBoolean();
        int[] ids = new int[numValues];
        int id = 0;
        if (VERBOSE)
        {
            DummySystem.@out.Println("Picking values: " + numValues);
        }

        for (int ord = 0; ord < numValues; ord++)
        {
            if (ord > 0 && Random().NextInt(100) < sameValuePct)
            {
                // Identical to old value
                docValues[ord] = docValues[Random().NextInt(ord)];
            }
            else
            {
                // Make a new random value
                byte[][] values = new byte[numDims][];
                for (int dim = 0; dim < numDims; dim++)
                {
                    values[dim] = new byte[numBytesPerDim];
                    Random().NextBytes(values[dim]);
                }

                docValues[ord] = values;
            }

            ids[ord] = id;
            if (singleValued || Random().NextInt(2) == 1)
            {
                id++;
            }
        }

        VerifyBinary(docValues, ids, numBytesPerDim);
    }

    // verify for byte[][] values
    private void VerifyBinary(byte[][][] docValues, int[] ids, int numBytesPerDim)
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        int numDims = docValues[0].Length;
        int bytesPerDim = docValues[0][0].Length;
        // Else we can get O(N^2) merging:
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < docValues.Length / 100)
        {
            iwc.SetMaxBufferedDocs(docValues.Length / 100);
        }

        iwc.SetCodec(GetCodec());
        Lucene.Store.Directory dir;
        if (docValues.Length > 100000)
        {
            dir = NewFSDirectory(CreateTempDir("TestPointQueries"));
        }
        else
        {
            dir = NewDirectory();
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numValues = docValues.Length;
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numValues=" + numValues + " numDims=" + numDims + " numBytesPerDim=" + numBytesPerDim);
        }

        int missingPct = Random().NextInt(100);
        int deletedPct = Random().NextInt(100);
        if (VERBOSE)
        {
            DummySystem.@out.Println("  missingPct=" + missingPct);
            DummySystem.@out.Println("  deletedPct=" + deletedPct);
        }

        System.BitSet missing = new System.BitSet();
        System.BitSet deleted = new System.BitSet();
        Lucene.Document.Document doc = null;
        int lastID = -1;
        for (int ord = 0; ord < numValues; ord++)
        {
            if (ord % 1000 == 0)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("Adding docs: " + ord);
                }
            }

            int id = ids[ord];
            if (id != lastID)
            {
                if (Random().NextInt(100) < missingPct)
                {
                    missing.Set(id);
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  missing id=" + id);
                    }
                }

                if (doc != null)
                {
                    w.AddDocument(doc);
                    if (Random().NextInt(100) < deletedPct)
                    {
                        int idToDelete = Random().NextInt(id);
                        w.DeleteDocuments(new Term("id", "" + idToDelete));
                        deleted.Set(idToDelete);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  delete id=" + idToDelete);
                        }
                    }
                }

                doc = new Lucene.Document.Document();
                doc.Add(NewStringField("id", "" + id, Field.Store.NO));
                doc.Add(new NumericDocValuesField("id", id));
                lastID = id;
            }

            if (missing[id] == false)
            {
                doc.Add(new BinaryPoint("value", docValues[ord]));
                doc.Add(new SortedNumericDocValuesField("value", 1));
                if (VERBOSE)
                {
                    DummySystem.@out.Println("id=" + id);
                    for (int dim = 0; dim < numDims; dim++)
                    {
                        DummySystem.@out.Println("  dim=" + dim + " value=" + BytesToString(docValues[ord][dim]));
                    }
                }
            }
        }

        w.AddDocument(doc);
        if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("  forceMerge(1)");
            }

            w.ForceMerge(1);
        }

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: use " + numThreads + " query threads; searcher=" + s);
        }

        IList<ThreadWrapper> threads = new List<ThreadWrapper>();
        int iters = AtLeast(100);
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean failed = new AtomicBoolean();
        for (int i = 0; i < numThreads; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper1(failed, startingGun, iters, numDims, bytesPerDim, s, r, numValues, ids, missing, deleted, docValues);
            thread.SetName("T" + i);
            thread.Start();
            threads.Add(thread);
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                _run();
            }
            catch (Exception e)
            {
                failed.Set(true);
                throw new Exception(nameof(Exception), e);
            }
        }

        private void _run()
        {
            startingGun.Await();
            for (int iter = 0; iter < iters && failed.Get() == false; iter++)
            {
                byte[][] lower = new byte[numDims][];
                byte[][] upper = new byte[numDims][];
                for (int dim = 0; dim < numDims; dim++)
                {
                    lower[dim] = new byte[bytesPerDim];
                    Random().NextBytes(lower[dim]);
                    upper[dim] = new byte[bytesPerDim];
                    Random().NextBytes(upper[dim]);
                    if (DummyArrays.CompareUnsigned(lower[dim], 0, bytesPerDim, upper[dim], 0, bytesPerDim) > 0)
                    {
                        byte[] x = lower[dim];
                        lower[dim] = upper[dim];
                        upper[dim] = x;
                    }
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("\n" + Thread.CurrentThread.GetName() + ": TEST: iter=" + iter);
                    for (int dim = 0; dim < numDims; dim++)
                    {
                        DummySystem.@out.Println("  dim=" + dim + " " + BytesToString(lower[dim]) + " TO " + BytesToString(upper[dim]));
                    }
                }

                Query query = BinaryPoint.NewRangeQuery("value", lower, upper);
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ":  using query: " + query);
                }

                FixedBitSet hits = s.Search(query, FixedBitSetCollector.CreateManager(r.MaxDoc()));
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + ":  hitCount: " + hits.Cardinality());
                }

                System.BitSet expected = new System.BitSet();
                for (int ord = 0; ord < numValues; ord++)
                {
                    int id = ids[ord];
                    if (missing[id] == false && deleted[id] == false && Matches(bytesPerDim, lower, upper, docValues[ord]))
                    {
                        expected.Set(id);
                    }
                }

                NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
                int failCount = 0;
                for (int docID = 0; docID < r.MaxDoc(); docID++)
                {
                    AssertEquals(docID, docIDToID.NextDoc());
                    int id = (int)(docIDToID.LongValue());
                    if (hits[docID] != expected[id])
                    {
                        DummySystem.@out.Println("FAIL: iter=" + iter + " id=" + id + " docID=" + docID + " expected=" + expected[id] + " but got " + hits[docID] + " deleted?=" + deleted[id] + " missing?=" + missing[id]);
                        for (int dim = 0; dim < numDims; dim++)
                        {
                            DummySystem.@out.Println("  dim=" + dim + " range: " + BytesToString(lower[dim]) + " TO " + BytesToString(upper[dim]));
                            failCount++;
                        }
                    }
                }

                if (failCount != 0)
                {
                    Fail(failCount + " hits were wrong");
                }
            }
        }

        private readonly AtomicBoolean failed;
        private readonly CountDownLatch startingGun;
        private readonly int iters;
        private readonly int numDims;
        private readonly int bytesPerDim;
        private readonly IndexSearcher s;
        private readonly IndexReader r;
        private readonly int numValues;
        private readonly int[] ids;
        private readonly System.BitSet missing;
        private readonly System.BitSet deleted;
        private readonly byte[][][] docValues;
        public AnonymousThreadWrapper1(AtomicBoolean failed, CountDownLatch startingGun, int iters, int numDims, int bytesPerDim, IndexSearcher s, IndexReader r, int numValues, int[] ids, System.BitSet missing, System.BitSet deleted, byte[][][] docValues)
        {
            this.failed = failed;
            this.startingGun = startingGun;
            this.iters = iters;
            this.numDims = numDims;
            this.bytesPerDim = bytesPerDim;
            this.s = s;
            this.r = r;
            this.numValues = numValues;
            this.ids = ids;
            this.missing = missing;
            this.deleted = deleted;
            this.docValues = docValues;
        }
    }

    internal static string BytesToString(byte[] bytes)
    {
        if (bytes == null)
        {
            return "null";
        }

        return NewBytesRef(bytes).ToString();
    }

    private static bool Matches(int bytesPerDim, byte[][] lower, byte[][] upper, byte[][] value)
    {
        int numDims = lower.Length;
        for (int dim = 0; dim < numDims; dim++)
        {
            if (DummyArrays.CompareUnsigned(value[dim], 0, bytesPerDim, lower[dim], 0, bytesPerDim) < 0)
            {
                // Value is below the lower bound, on this dim
                return false;
            }

            if (DummyArrays.CompareUnsigned(value[dim], 0, bytesPerDim, upper[dim], 0, bytesPerDim) > 0)
            {
                // Value is above the upper bound, on this dim
                return false;
            }
        }

        return true;
    }

    private static long RandomValue()
    {
        if (valueRange == 0)
        {
            return Random().NextLong();
        }
        else
        {
            return valueMid + TestUtil.NextInt(Random(), -valueRange, valueRange);
        }
    }

    public virtual void TestMinMaxLong()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MinValue));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MaxValue));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, 0L)));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", 0L, long.MaxValue)));
        AssertEquals(2, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, long.MaxValue)));
        IOUtils.Dispose(r, w, dir);
    }

    private static byte[] ToUTF8(string s)
    {
        return s.GetBytes(Encoding.UTF8);
    }

    // Right zero pads:
    private static byte[] ToUTF8(string s, int length)
    {
        byte[] bytes = s.GetBytes(Encoding.UTF8);
        if (length < bytes.Length)
        {
            throw new ArgumentException("length=" + length + " but string's UTF8 bytes has length=" + bytes.Length);
        }

        byte[] result = new byte[length];
        Array.Copy(bytes, 0, result, 0, bytes.Length);
        return result;
    }

    public virtual void TestBasicSortedSet()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryPoint("value", ToUTF8("abc")));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new BinaryPoint("value", ToUTF8("def")));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("aaa"), ToUTF8("bbb"))));
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("c", 3), ToUTF8("e", 3))));
        AssertEquals(2, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("a", 3), ToUTF8("z", 3))));
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("", 3), ToUTF8("abc"))));
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("a", 3), ToUTF8("abc"))));
        AssertEquals(0, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("a", 3), ToUTF8("abb"))));
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("def"), ToUTF8("zzz"))));
        AssertEquals(1, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8(("def")), ToUTF8("z", 3))));
        AssertEquals(0, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("deg"), ToUTF8("z", 3))));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestLongMinMaxNumeric()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MinValue));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MaxValue));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(2, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, long.MaxValue)));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, long.MaxValue - 1)));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", long.MinValue + 1, long.MaxValue)));
        AssertEquals(0, s.Count(LongPoint.NewRangeQuery("value", long.MinValue + 1, long.MaxValue - 1)));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestLongMinMaxSortedSet()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MinValue));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MaxValue));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(2, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, long.MaxValue)));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", long.MinValue, long.MaxValue - 1)));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("value", long.MinValue + 1, long.MaxValue)));
        AssertEquals(0, s.Count(LongPoint.NewRangeQuery("value", long.MinValue + 1, long.MaxValue - 1)));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestSortedSetNoOrdsMatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryPoint("value", ToUTF8("a")));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new BinaryPoint("value", ToUTF8("z")));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(BinaryPoint.NewRangeQuery("value", ToUTF8("m"), ToUTF8("m"))));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestNumericNoValuesMatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("value", 17));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("value", 22));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(0, s.Count(LongPoint.NewRangeQuery("value", 17L, 13L)));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestNoDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.AddDocument(new Lucene.Document.Document());
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(LongPoint.NewRangeQuery("value", 17L, 13L)));
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestWrongNumDims()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MinValue));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        // no wrapping, else the exc might happen in executor thread:
        IndexSearcher s = new IndexSearcher(r);
        byte[][] point = new byte[2][];
        point[0] = new byte[8];
        point[1] = new byte[8];
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            s.Count(BinaryPoint.NewRangeQuery("value", point, point));
        }));
        AssertEquals("field=\"value\" was indexed with numIndexDimensions=1 but this query has numDims=2", expected.GetMessage());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestWrongNumBytes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("value", long.MinValue));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        // no wrapping, else the exc might happen in executor thread:
        IndexSearcher s = new IndexSearcher(r);
        byte[][] point = new byte[1][];
        point[0] = new byte[10];
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            s.Count(BinaryPoint.NewRangeQuery("value", point, point));
        }));
        AssertEquals("field=\"value\" was indexed with bytesPerDim=8 but this query has bytesPerDim=10", expected.GetMessage());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestAllPointDocsWereDeletedAndThenMergedAgain()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        doc.Add(new LongPoint("value", 0L));
        w.AddDocument(doc);
        // Add document that won't be deleted to avoid IW dropping
        // segment below since it's 100% deleted:
        w.AddDocument(new Lucene.Document.Document());
        w.Commit();
        // Need another segment so we invoke BKDWriter.merge
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        doc.Add(new LongPoint("value", 0L));
        w.AddDocument(doc);
        w.AddDocument(new Lucene.Document.Document());
        w.DeleteDocuments(new Term("id", "0"));
        w.ForceMerge(1);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        doc.Add(new LongPoint("value", 0L));
        w.AddDocument(doc);
        w.AddDocument(new Lucene.Document.Document());
        w.DeleteDocuments(new Term("id", "0"));
        w.ForceMerge(1);
        IOUtils.Dispose(w, dir);
    }

    private static Codec GetCodec()
    {
        if (Codec.GetDefault().GetName().Equals("Lucene84"))
        {
            int maxPointsInLeafNode = TestUtil.NextInt(Random(), 16, 2048);
            double maxMBSortInHeap = 5.0 + (3 * Random().NextDouble());
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: using Lucene60PointsFormat with maxPointsInLeafNode=" + maxPointsInLeafNode + " and maxMBSortInHeap=" + maxMBSortInHeap);
            }

            return new AnonymousFilterCodec("Lucene84", Codec.GetDefault(), maxPointsInLeafNode, maxMBSortInHeap);
        }
        else
        {
            return Codec.GetDefault();
        }
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        private int maxPointsInLeafNode;
        private double maxMBSortInHeap;

        public AnonymousPointsFormat(int maxPointsInLeafNode, double maxMBSortInHeap)
        {
            this.maxPointsInLeafNode = maxPointsInLeafNode;
            this.maxMBSortInHeap = maxMBSortInHeap;
        }

        public override PointsWriter FieldsWriter(SegmentWriteState writeState)
        {
            return new Lucene90PointsWriter(writeState, maxPointsInLeafNode, maxMBSortInHeap);
        }

        public override PointsReader FieldsReader(SegmentReadState readState)
        {
            return new Lucene90PointsReader(readState);
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private readonly int maxPointsInLeafNode;
        private readonly double maxMBSortInHeap;

        public AnonymousFilterCodec(string name, Codec @delegate, int maxPointsInLeafNode, double maxMBSortInHeap) : base(name, @delegate)
        {
            this.maxPointsInLeafNode = maxPointsInLeafNode;
            this.maxMBSortInHeap = maxMBSortInHeap;
        }

        public override PointsFormat PointsFormat()
        {
            return new AnonymousPointsFormat(maxPointsInLeafNode, maxMBSortInHeap);
        }
    }

    public virtual void TestExactPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LongPoint("long", 5L));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 42));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new FloatPoint("float", 2.0F));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new DoublePoint("double", 1.0));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(1, s.Count(IntPoint.NewExactQuery("int", 42)));
        AssertEquals(0, s.Count(IntPoint.NewExactQuery("int", 41)));
        AssertEquals(1, s.Count(LongPoint.NewExactQuery("long", 5L)));
        AssertEquals(0, s.Count(LongPoint.NewExactQuery("long", -1L)));
        AssertEquals(1, s.Count(FloatPoint.NewExactQuery("float", 2.0F)));
        AssertEquals(0, s.Count(FloatPoint.NewExactQuery("float", 1.0F)));
        AssertEquals(1, s.Count(DoublePoint.NewExactQuery("double", 1.0)));
        AssertEquals(0, s.Count(DoublePoint.NewExactQuery("double", 2.0)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        // ints
        AssertEquals("field:[1 TO 2]", IntPoint.NewRangeQuery("field", 1, 2).ToString());
        AssertEquals("field:[-2 TO 1]", IntPoint.NewRangeQuery("field", -2, 1).ToString());
        // longs
        AssertEquals("field:[1099511627776 TO 2199023255552]", LongPoint.NewRangeQuery("field", 1L << 40, 1L << 41).ToString());
        AssertEquals("field:[-5 TO 6]", LongPoint.NewRangeQuery("field", -5L, 6L).ToString());
        // floats
        AssertEquals("field:[1.3 TO 2.5]", FloatPoint.NewRangeQuery("field", 1.3F, 2.5F).ToString());
        AssertEquals("field:[-2.9 TO 1.0]", FloatPoint.NewRangeQuery("field", -2.9F, 1.0F).ToString());
        // doubles
        AssertEquals("field:[1.3 TO 2.5]", DoublePoint.NewRangeQuery("field", 1.3, 2.5).ToString());
        AssertEquals("field:[-2.9 TO 1.0]", DoublePoint.NewRangeQuery("field", -2.9, 1.0).ToString());
        // n-dimensional double
        AssertEquals("field:[1.3 TO 2.5],[-2.9 TO 1.0]", DoublePoint.NewRangeQuery("field", new double[] { 1.3, -2.9 }, new double[] { 2.5, 1.0 }).ToString());
    }

    private int[] ToArray(HashSet<int> valuesSet)
    {
        int[] values = new int[valuesSet.Count];
        int upto = 0;
        foreach (int value in valuesSet)
        {
            values[upto++] = value;
        }

        return values;
    }

    private static int RandomIntValue(int? min, int? max)
    {
        if (min == null || max == null)
        {
            return Random().NextInt();
        }
        else
        {
            return TestUtil.NextInt(Random(), min.Value, max.Value);
        }
    }

    public virtual void TestRandomPointInSetQuery()
    {
        bool useNarrowRange = Random().NextBoolean();
        int? valueMin;
        int? valueMax;
        int numValues;
        if (useNarrowRange)
        {
            int gap = Random().NextInt(100);
            valueMin = Random().NextInt(int.MaxValue - gap);
            valueMax = valueMin + gap;
            numValues = TestUtil.NextInt(Random(), 1, gap + 1);
        }
        else
        {
            valueMin = null;
            valueMax = null;
            numValues = TestUtil.NextInt(Random(), 1, 100);
        }

        HashSet<int> valuesSet = new HashSet<int>();
        while (valuesSet.Count < numValues)
        {
            valuesSet.Add(RandomIntValue(valueMin, valueMax));
        }

        int[] values = ToArray(valuesSet);
        int numDocs = TestUtil.NextInt(Random(), 1, 10000);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numValues=" + numValues + " numDocs=" + numDocs);
        }

        Lucene.Store.Directory dir;
        if (numDocs > 100000)
        {
            dir = NewFSDirectory(CreateTempDir("TestPointQueries"));
        }
        else
        {
            dir = NewDirectory();
        }

        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        int[] docValues = new int[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            int x = values[Random().NextInt(values.Length)];
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new IntPoint("int", x));
            docValues[i] = x;
            w.AddDocument(doc);
        }

        if (Random().NextBoolean())
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("  forceMerge(1)");
            }

            w.ForceMerge(1);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r, false);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: use " + numThreads + " query threads; searcher=" + s);
        }

        IList<ThreadWrapper> threads = new List<ThreadWrapper>();
        int iters = AtLeast(100);
        CountDownLatch startingGun = new CountDownLatch(1);
        AtomicBoolean failed = new AtomicBoolean();
        for (int i = 0; i < numThreads; i++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper2(this, failed, startingGun, iters, values, docValues, s);
            thread.SetName("T" + i);
            thread.Start();
            threads.Add(thread);
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                _run();
            }
            catch (Exception e)
            {
                failed.Set(true);
                throw new Exception(nameof(Exception), e);
            }
        }

        private void _run()
        {
            startingGun.Await();
            for (int iter = 0; iter < iters && failed.Get() == false; iter++)
            {
                int numValidValuesToQuery = Random().NextInt(values.Length);
                HashSet<int> valuesToQuery = new HashSet<int>();
                while (valuesToQuery.Count < numValidValuesToQuery)
                {
                    valuesToQuery.Add(values[Random().NextInt(values.Length)]);
                }

                int numExtraValuesToQuery = Random().NextInt(20);
                while (valuesToQuery.Count < numValidValuesToQuery + numExtraValuesToQuery)
                {
                    valuesToQuery.Add(Random().NextInt());
                }

                int expectedCount = 0;
                foreach (int value in docValues)
                {
                    if (valuesToQuery.Contains(value))
                    {
                        expectedCount++;
                    }
                }

                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: thread=" + Thread.CurrentThread + " values=" + valuesToQuery + " expectedCount=" + expectedCount);
                }

                AssertEquals(expectedCount, s.Count(IntPoint.NewSetQuery("int", this.pclass.ToArray(valuesToQuery))));
            }
        }

        private readonly TestPointQueries pclass;
        private readonly AtomicBoolean failed;
        private readonly CountDownLatch startingGun;
        private readonly int iters;
        private readonly int[] values;
        private readonly int[] docValues;
        private readonly IndexSearcher s;
        public AnonymousThreadWrapper2(TestPointQueries pclass, AtomicBoolean failed, CountDownLatch startingGun, int iters, int[] values, int[] docValues, IndexSearcher s)
        {
            this.pclass = pclass;
            this.failed = failed;
            this.startingGun = startingGun;
            this.iters = iters;
            this.values = values;
            this.docValues = docValues;
            this.s = s;
        }
    }

    // TODO: in the future, if there is demand for real usage, we can "graduate" this test-only query
    // factory as IntPoint.newMultiSetQuery or
    // something (and same for other XXXPoint classes):
    private static Query NewMultiDimIntSetQuery(string field, int numDims, params int[] valuesIn)
    {
        if (valuesIn.Length % numDims != 0)
        {
            throw new ArgumentException("incongruent number of values: valuesIn.length=" + valuesIn.Length + " but numDims=" + numDims);
        }

        // Pack all values:
        byte[][] packedValues = new byte[valuesIn.Length / numDims][];
        for (int i = 0; i < packedValues.Length; i++)
        {
            byte[] packedValue = new byte[numDims * sizeof(int)];
            packedValues[i] = packedValue;
            for (int dim = 0; dim < numDims; dim++)
            {
                IntPoint.EncodeDimension(valuesIn[i * numDims + dim], packedValue, dim * sizeof(int));
            }
        }

        // Sort:
        DummyArrays.Sort(packedValues, new AnonymousIComparer());
        BytesRef value = new BytesRef();
        value.length = numDims * sizeof(int);
        return new AnonymousPointInSetQuery(field, numDims, sizeof(int), new AnonymousStream(packedValues,value));
    }

    private sealed class AnonymousIComparer : IComparer<byte[]>
    {
        public int Compare(byte[] a, byte[] b)
        {
            return DummyArrays.CompareUnsigned(a, 0, a.Length, b, 0, a.Length);
        }
    }

    private sealed class AnonymousPointInSetQuery : PointInSetQuery
    {
        public AnonymousPointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] value)
        {
            if (Asserts.Enabled && !(value.Length == numDims * sizeof(int)))
                throw new InvalidOperationException("value.length==numDims*sizeof(int)");
            StringBuilder sb = new StringBuilder();
            for (int dim = 0; dim < numDims; dim++)
            {
                if (dim > 0)
                {
                    sb.Append(',');
                }

                sb.Append(Convert.ToString(IntPoint.DecodeDimension(value, dim * sizeof(int))));
            }

            return sb.ToString();
        }
    }

    private sealed class AnonymousStream : PointInSetQuery.Stream
    {
        internal int upto;
        private byte[][] packedValues;
        private BytesRef value;

        public AnonymousStream(byte[][] packedValues, BytesRef value)
        {
            this.packedValues = packedValues;
            this.value = value;
        }

        public override BytesRef Next()
        {
            if (upto >= packedValues.Length)
            {
                return null;
            }

            value.bytes = packedValues[upto];
            upto++;
            return value;
        }
    }

    public virtual void TestBasicMultiDimPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17, 42));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 41)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 42)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, -7, -7, 17, 42)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 42, -14, -14)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValueMultiDimPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17, 42));
        doc.Add(new IntPoint("int", 34, 79));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 41)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 42)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 42, 34, 79)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, -7, -7, 17, 42)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, -7, -7, 34, 79)));
        AssertEquals(1, s.Count(NewMultiDimIntSetQuery("int", 2, 17, 42, -14, -14)));
        AssertEquals("int:{-14,-14 17,42}", NewMultiDimIntSetQuery("int", 2, 17, 42, -14, -14).ToString());
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestManyEqualValuesMultiDimPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int zeroCount = 0;
        for (int i = 0; i < 10000; i++)
        {
            int x = Random().NextInt(2);
            if (x == 0)
            {
                zeroCount++;
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new IntPoint("int", x, x));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(zeroCount, s.Count(NewMultiDimIntSetQuery("int", 2, 0, 0)));
        AssertEquals(10000 - zeroCount, s.Count(NewMultiDimIntSetQuery("int", 2, 1, 1)));
        AssertEquals(0, s.Count(NewMultiDimIntSetQuery("int", 2, 2, 2)));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidMultiDimPointInSetQuery()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NewMultiDimIntSetQuery("int", 2, 3, 4, 5);
        }));
        AssertEquals("incongruent number of values: valuesIn.length=3 but numDims=2", expected.GetMessage());
    }

    public virtual void TestBasicPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17));
        doc.Add(new LongPoint("long", 17L));
        doc.Add(new FloatPoint("float", 17.0F));
        doc.Add(new DoublePoint("double", 17.0));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 17 }));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 42));
        doc.Add(new LongPoint("long", 42L));
        doc.Add(new FloatPoint("float", 42.0F));
        doc.Add(new DoublePoint("double", 42.0));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 42 }));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 97));
        doc.Add(new LongPoint("long", 97L));
        doc.Add(new FloatPoint("float", 97.0F));
        doc.Add(new DoublePoint("double", 97.0));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 97 }));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int", 16)));
        AssertEquals(1, s.Count(IntPoint.NewSetQuery("int", 17)));
        AssertEquals(3, s.Count(IntPoint.NewSetQuery("int", 17, 97, 42)));
        AssertEquals(3, s.Count(IntPoint.NewSetQuery("int", -7, 17, 42, 97)));
        AssertEquals(3, s.Count(IntPoint.NewSetQuery("int", 17, 20, 42, 97)));
        AssertEquals(3, s.Count(IntPoint.NewSetQuery("int", 17, 105, 42, 97)));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long", 16)));
        AssertEquals(1, s.Count(LongPoint.NewSetQuery("long", 17)));
        AssertEquals(3, s.Count(LongPoint.NewSetQuery("long", 17, 97, 42)));
        AssertEquals(3, s.Count(LongPoint.NewSetQuery("long", -7, 17, 42, 97)));
        AssertEquals(3, s.Count(LongPoint.NewSetQuery("long", 17, 20, 42, 97)));
        AssertEquals(3, s.Count(LongPoint.NewSetQuery("long", 17, 105, 42, 97)));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float", 16)));
        AssertEquals(1, s.Count(FloatPoint.NewSetQuery("float", 17)));
        AssertEquals(3, s.Count(FloatPoint.NewSetQuery("float", 17, 97, 42)));
        AssertEquals(3, s.Count(FloatPoint.NewSetQuery("float", -7, 17, 42, 97)));
        AssertEquals(3, s.Count(FloatPoint.NewSetQuery("float", 17, 20, 42, 97)));
        AssertEquals(3, s.Count(FloatPoint.NewSetQuery("float", 17, 105, 42, 97)));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double", 16)));
        AssertEquals(1, s.Count(DoublePoint.NewSetQuery("double", 17)));
        AssertEquals(3, s.Count(DoublePoint.NewSetQuery("double", 17, 97, 42)));
        AssertEquals(3, s.Count(DoublePoint.NewSetQuery("double", -7, 17, 42, 97)));
        AssertEquals(3, s.Count(DoublePoint.NewSetQuery("double", 17, 20, 42, 97)));
        AssertEquals(3, s.Count(DoublePoint.NewSetQuery("double", 17, 105, 42, 97)));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 16 })));
        AssertEquals(1, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 })));
        AssertEquals(3, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 }, new byte[] { 0, 97 }, new byte[] { 0, 42 })));
        AssertEquals(3, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, unchecked((byte)-7) }, new byte[] { 0, 17 }, new byte[] { 0, 42 }, new byte[] { 0, 97 })));
        AssertEquals(3, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 }, new byte[] { 0, 20 }, new byte[] { 0, 42 }, new byte[] { 0, 97 })));
        AssertEquals(3, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 }, new byte[] { 0, 105 }, new byte[] { 0, 42 }, new byte[] { 0, 97 })));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Boxed methods for primitive types should behave the same as unboxed: just sugar
    /// </summary>
    public virtual void TestPointIntSetBoxed()
    {
        AssertEquals(IntPoint.NewSetQuery("foo", 1, 2, 3), IntPoint.NewSetQuery("foo", DummyArrays.AsArray(1, 2, 3)));
        AssertEquals(FloatPoint.NewSetQuery("foo", 1F, 2F, 3F), FloatPoint.NewSetQuery("foo", DummyArrays.AsList(1F, 2F, 3F)));
        AssertEquals(LongPoint.NewSetQuery("foo", 1L, 2L, 3L), LongPoint.NewSetQuery("foo", DummyArrays.AsArray(1L, 2L, 3L)));
        AssertEquals(DoublePoint.NewSetQuery("foo", 1D, 2D, 3D), DoublePoint.NewSetQuery("foo", DummyArrays.AsArray(1D, 2D, 3D)));
    }

    public virtual void TestBasicMultiValuedPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17));
        doc.Add(new IntPoint("int", 42));
        doc.Add(new LongPoint("long", 17L));
        doc.Add(new LongPoint("long", 42L));
        doc.Add(new FloatPoint("float", 17.0F));
        doc.Add(new FloatPoint("float", 42.0F));
        doc.Add(new DoublePoint("double", 17.0));
        doc.Add(new DoublePoint("double", 42.0));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 17 }));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 42 }));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int", 16)));
        AssertEquals(1, s.Count(IntPoint.NewSetQuery("int", 17)));
        AssertEquals(1, s.Count(IntPoint.NewSetQuery("int", 17, 97, 42)));
        AssertEquals(1, s.Count(IntPoint.NewSetQuery("int", -7, 17, 42, 97)));
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int", 16, 20, 41, 97)));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long", 16)));
        AssertEquals(1, s.Count(LongPoint.NewSetQuery("long", 17)));
        AssertEquals(1, s.Count(LongPoint.NewSetQuery("long", 17, 97, 42)));
        AssertEquals(1, s.Count(LongPoint.NewSetQuery("long", -7, 17, 42, 97)));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long", 16, 20, 41, 97)));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float", 16)));
        AssertEquals(1, s.Count(FloatPoint.NewSetQuery("float", 17)));
        AssertEquals(1, s.Count(FloatPoint.NewSetQuery("float", 17, 97, 42)));
        AssertEquals(1, s.Count(FloatPoint.NewSetQuery("float", -7, 17, 42, 97)));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float", 16, 20, 41, 97)));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double", 16)));
        AssertEquals(1, s.Count(DoublePoint.NewSetQuery("double", 17)));
        AssertEquals(1, s.Count(DoublePoint.NewSetQuery("double", 17, 97, 42)));
        AssertEquals(1, s.Count(DoublePoint.NewSetQuery("double", -7, 17, 42, 97)));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double", 16, 20, 41, 97)));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 16 })));
        AssertEquals(1, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 })));
        AssertEquals(1, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 17 }, new byte[] { 0, 97 }, new byte[] { 0, 42 })));
        AssertEquals(1, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, unchecked((byte)-7) }, new byte[] { 0, 17 }, new byte[] { 0, 42 }, new byte[] { 0, 97 })));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0, 16 }, new byte[] { 0, 20 }, new byte[] { 0, 41 }, new byte[] { 0, 97 })));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyPointInSetQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("int", 17));
        doc.Add(new LongPoint("long", 17L));
        doc.Add(new FloatPoint("float", 17.0F));
        doc.Add(new DoublePoint("double", 17.0));
        doc.Add(new BinaryPoint("bytes", new byte[] { 0, 17 }));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int")));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long")));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float")));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double")));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes")));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointInSetQueryManyEqualValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int zeroCount = 0;
        for (int i = 0; i < 10000; i++)
        {
            int x = Random().NextInt(2);
            if (x == 0)
            {
                zeroCount++;
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new IntPoint("int", x));
            doc.Add(new LongPoint("long", (long)(x)));
            doc.Add(new FloatPoint("float", (float)(x)));
            doc.Add(new DoublePoint("double", (double)(x)));
            doc.Add(new BinaryPoint("bytes", new byte[] { (byte)(x) }));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 0)));
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 0, -7)));
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(IntPoint.NewSetQuery("int", 1)));
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int", 2)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 0)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 0, -7)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(LongPoint.NewSetQuery("long", 1)));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long", 2)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 0)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 0, -7)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(FloatPoint.NewSetQuery("float", 1)));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float", 2)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 0)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 0, -7)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(DoublePoint.NewSetQuery("double", 1)));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double", 2)));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0 })));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0 }, new byte[] { unchecked((byte)-7) })));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 7 }, new byte[] { 0 })));
        AssertEquals(10000 - zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 1 })));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 2 })));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointRangeQueryManyEqualValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int cardinality = TestUtil.NextInt(Random(), 2, 20);
        int zeroCount = 0;
        int oneCount = 0;
        for (int i = 0; i < 10000; i++)
        {
            int x = Random().NextInt(cardinality);
            if (x == 0)
            {
                zeroCount++;
            }
            else if (x == 1)
            {
                oneCount++;
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new IntPoint("int", x));
            doc.Add(new LongPoint("long", (long)(x)));
            doc.Add(new FloatPoint("float", (float)(x)));
            doc.Add(new DoublePoint("double", (double)(x)));
            doc.Add(new BinaryPoint("bytes", new byte[] { (byte)(x) }));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(zeroCount, s.Count(IntPoint.NewRangeQuery("int", 0, 0)));
        AssertEquals(oneCount, s.Count(IntPoint.NewRangeQuery("int", 1, 1)));
        AssertEquals(zeroCount + oneCount, s.Count(IntPoint.NewRangeQuery("int", 0, 1)));
        AssertEquals(10000 - zeroCount - oneCount, s.Count(IntPoint.NewRangeQuery("int", 2, cardinality)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewRangeQuery("long", 0, 0)));
        AssertEquals(oneCount, s.Count(LongPoint.NewRangeQuery("long", 1, 1)));
        AssertEquals(zeroCount + oneCount, s.Count(LongPoint.NewRangeQuery("long", 0, 1)));
        AssertEquals(10000 - zeroCount - oneCount, s.Count(LongPoint.NewRangeQuery("long", 2, cardinality)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewRangeQuery("float", 0, 0)));
        AssertEquals(oneCount, s.Count(FloatPoint.NewRangeQuery("float", 1, 1)));
        AssertEquals(zeroCount + oneCount, s.Count(FloatPoint.NewRangeQuery("float", 0, 1)));
        AssertEquals(10000 - zeroCount - oneCount, s.Count(FloatPoint.NewRangeQuery("float", 2, cardinality)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewRangeQuery("double", 0, 0)));
        AssertEquals(oneCount, s.Count(DoublePoint.NewRangeQuery("double", 1, 1)));
        AssertEquals(zeroCount + oneCount, s.Count(DoublePoint.NewRangeQuery("double", 0, 1)));
        AssertEquals(10000 - zeroCount - oneCount, s.Count(DoublePoint.NewRangeQuery("double", 2, cardinality)));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewRangeQuery("bytes", new byte[] { 0 }, new byte[] { 0 })));
        AssertEquals(oneCount, s.Count(BinaryPoint.NewRangeQuery("bytes", new byte[] { 1 }, new byte[] { 1 })));
        AssertEquals(zeroCount + oneCount, s.Count(BinaryPoint.NewRangeQuery("bytes", new byte[] { 0 }, new byte[] { 1 })));
        AssertEquals(10000 - zeroCount - oneCount, s.Count(BinaryPoint.NewRangeQuery("bytes", new byte[] { 2 }, new byte[] { (byte)(cardinality) })));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointInSetQueryManyEqualValuesWithBigGap()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(GetCodec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int zeroCount = 0;
        for (int i = 0; i < 10000; i++)
        {
            int x = 200 * Random().NextInt(2);
            if (x == 0)
            {
                zeroCount++;
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new IntPoint("int", x));
            doc.Add(new LongPoint("long", (long)(x)));
            doc.Add(new FloatPoint("float", (float)(x)));
            doc.Add(new DoublePoint("double", (double)(x)));
            doc.Add(new BinaryPoint("bytes", new byte[] { (byte)(x) }));
            w.AddDocument(doc);
        }

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r, false);
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 0)));
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 0, -7)));
        AssertEquals(zeroCount, s.Count(IntPoint.NewSetQuery("int", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(IntPoint.NewSetQuery("int", 200)));
        AssertEquals(0, s.Count(IntPoint.NewSetQuery("int", 2)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 0)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 0, -7)));
        AssertEquals(zeroCount, s.Count(LongPoint.NewSetQuery("long", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(LongPoint.NewSetQuery("long", 200)));
        AssertEquals(0, s.Count(LongPoint.NewSetQuery("long", 2)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 0)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 0, -7)));
        AssertEquals(zeroCount, s.Count(FloatPoint.NewSetQuery("float", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(FloatPoint.NewSetQuery("float", 200)));
        AssertEquals(0, s.Count(FloatPoint.NewSetQuery("float", 2)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 0)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 0, -7)));
        AssertEquals(zeroCount, s.Count(DoublePoint.NewSetQuery("double", 7, 0)));
        AssertEquals(10000 - zeroCount, s.Count(DoublePoint.NewSetQuery("double", 200)));
        AssertEquals(0, s.Count(DoublePoint.NewSetQuery("double", 2)));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0 })));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 0 }, new byte[] { unchecked((byte)-7) })));
        AssertEquals(zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 7 }, new byte[] { 0 })));
        AssertEquals(10000 - zeroCount, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { (byte)(200) })));
        AssertEquals(0, s.Count(BinaryPoint.NewSetQuery("bytes", new byte[] { 2 })));
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidPointInSetQuery()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AnonymousPointInSetQuery1("foo", 3, 4, new AnonymousStream1());
        }));
        AssertEquals("packed point length should be 12 but got 3; field=\"foo\" numDims=3 bytesPerDim=4", expected.GetMessage());
    }

    private sealed class AnonymousPointInSetQuery1 : PointInSetQuery
    {
        public AnonymousPointInSetQuery1(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] point)
        {
            return DummyArrays.ToString(point);
        }
    }

    private sealed class AnonymousStream1 : PointInSetQuery.Stream
    {
        public override BytesRef Next()
        {
            return NewBytesRef(new byte[3]);
        }
    }

    public virtual void TestInvalidPointInSetBinaryQuery()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            BinaryPoint.NewSetQuery("bytes", new byte[] { 2 }, new byte[0]);
        }));
        AssertEquals("all byte[] must be the same length, but saw 1 and 0", expected.GetMessage());
    }

    public virtual void TestPointInSetQueryToString()
    {
        // int
        AssertEquals("int:{-42 18}", IntPoint.NewSetQuery("int", -42, 18).ToString());
        // long
        AssertEquals("long:{-42 18}", LongPoint.NewSetQuery("long", -42L, 18L).ToString());
        // float
        AssertEquals("float:{-42.0 18.0}", FloatPoint.NewSetQuery("float", -42.0F, 18.0F).ToString());
        // double
        AssertEquals("double:{-42.0 18.0}", DoublePoint.NewSetQuery("double", -42.0, 18.0).ToString());
        // binary
        AssertEquals("bytes:{[12] [2a]}", BinaryPoint.NewSetQuery("bytes", new byte[] { 42 }, new byte[] { 18 }).ToString());
    }

    public virtual void TestPointInSetQueryGetPackedPoints()
    {
        int numValues = RandomIntValue(1, 32);
        IList<byte[]> values = new List<byte[]>(numValues);
        for (byte i = 0; i < numValues; i++)
        {
            values.Add(new byte[] { i });
        }

        PointInSetQuery query = (PointInSetQuery)(BinaryPoint.NewSetQuery("field", values.ToArray()));
        ICollection<byte[]> packedPoints = query.GetPackedPoints();
        AssertEquals(numValues, packedPoints.Count);
        IEnumerator<byte[]> iterator = packedPoints.GetEnumerator();
        foreach (byte[] expectedValue in values)
        {
            AssertArrayEquals(expectedValue, iterator.Next());
        }

        ExpectThrows<NoSuchElementException>(typeof(NoSuchElementException), (() => iterator.Next()));
        AssertFalse(iterator.MoveNext());
    }

    public virtual void TestRangeOptimizesIfAllPointsMatch()
    {
        int numDims = TestUtil.NextInt(Random(), 1, 3);
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        int[] value = new int[numDims];
        for (int i = 0; i < numDims; ++i)
        {
            value[i] = TestUtil.NextInt(Random(), 1, 10);
        }

        doc.Add(new IntPoint("point", value));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        int[] lowerBound = new int[numDims];
        int[] upperBound = new int[numDims];
        for (int i = 0; i < numDims; ++i)
        {
            lowerBound[i] = value[i] - Random().NextInt(1);
            upperBound[i] = value[i] + Random().NextInt(1);
        }

        Query query = IntPoint.NewRangeQuery("point", lowerBound, upperBound);
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
        Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertEquals(DocIdSetIterator.All(1).GetType(), scorer.GetEnumerator().GetType());
        // When not all documents in the query have a value, the optimization is not applicable
        reader.Dispose();
        w.AddDocument(new Lucene.Document.Document());
        w.ForceMerge(1);
        reader = w.GetReader();
        searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
        scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertNotEquals(DocIdSetIterator.All(1).GetType(), scorer.GetEnumerator().GetType());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointRangeWeightCount()
    {
        // the optimization for Weight#count kicks in only when the number of dimensions is 1
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numPoints = Random().NextInt(1, 10);
        int[] points = new int[numPoints];
        int numQueries = Random().NextInt(1, 10);
        int[] lowerBound = new int[numQueries];
        int[] upperBound = new int[numQueries];
        int[] expectedCount = new int[numQueries];
        for (int i = 0; i < numQueries; i++)
        {
            // generate random queries
            lowerBound[i] = Random().NextInt(1, 10);
            // allow malformed ranges where upperBound could be less than lowerBound
            upperBound[i] = Random().NextInt(1, 10);
        }

        for (int i = 0; i < numPoints; i++)
        {
            // generate random 1D points
            points[i] = Random().NextInt(1, 10);
            if (Random().NextBoolean())
            {
                // the doc may have at-most 1 point
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new IntPoint("point", points[i]));
                w.AddDocument(doc);
                for (int j = 0; j < numQueries; j++)
                {
                    // calculate the number of points that lie within the query range
                    if (lowerBound[j] <= points[i] && points[i] <= upperBound[j])
                    {
                        expectedCount[j]++;
                    }
                }
            }
        }

        w.Commit();
        w.ForceMerge(1);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        if (searcher.leafContexts.IsEmpty() == false)
        {
            // we need at least 1 leaf in the segment
            for (int i = 0; i < numQueries; i++)
            {
                Query query = IntPoint.NewRangeQuery("point", lowerBound[i], upperBound[i]);
                Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
                AssertEquals(expectedCount[i], weight.Count(searcher.leafContexts[0]));
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointRangeEquals()
    {
        Query q1, q2;
        q1 = IntPoint.NewRangeQuery("a", 0, 1000);
        q2 = IntPoint.NewRangeQuery("a", 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(IntPoint.NewRangeQuery("a", 1, 1000)));
        AssertFalse(q1.Equals(IntPoint.NewRangeQuery("b", 0, 1000)));
        q1 = LongPoint.NewRangeQuery("a", 0, 1000);
        q2 = LongPoint.NewRangeQuery("a", 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(LongPoint.NewRangeQuery("a", 1, 1000)));
        q1 = FloatPoint.NewRangeQuery("a", 0, 1000);
        q2 = FloatPoint.NewRangeQuery("a", 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(FloatPoint.NewRangeQuery("a", 1, 1000)));
        q1 = DoublePoint.NewRangeQuery("a", 0, 1000);
        q2 = DoublePoint.NewRangeQuery("a", 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(DoublePoint.NewRangeQuery("a", 1, 1000)));
        byte[] zeros = new byte[5];
        byte[] ones = new byte[5];
        DummyArrays.Fill(ones, (byte)(0xff));
        q1 = BinaryPoint.NewRangeQuery("a", new byte[][] { zeros }, new byte[][] { ones });
        q2 = BinaryPoint.NewRangeQuery("a", new byte[][] { zeros }, new byte[][] { ones });
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        byte[] other = (byte[])ones.Clone();
        other[2] = (byte)(5);
        AssertFalse(q1.Equals(BinaryPoint.NewRangeQuery("a", new byte[][] { zeros }, new byte[][] { other })));
    }

    public virtual void TestPointExactEquals()
    {
        Query q1, q2;
        q1 = IntPoint.NewExactQuery("a", 1000);
        q2 = IntPoint.NewExactQuery("a", 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(IntPoint.NewExactQuery("a", 1)));
        AssertFalse(q1.Equals(IntPoint.NewExactQuery("b", 1000)));
        AssertTrue(q1 is PointRangeQuery && q2 is PointRangeQuery);
        PointRangeQuery pq1 = (PointRangeQuery)(q1);
        PointRangeQuery pq2 = (PointRangeQuery)(q2);
        AssertTrue(DummyArrays.Equals(pq1.GetLowerPoint(), pq2.GetLowerPoint()));
        AssertTrue(DummyArrays.Equals(pq1.GetUpperPoint(), pq2.GetUpperPoint()));
        q1 = LongPoint.NewExactQuery("a", 1000);
        q2 = LongPoint.NewExactQuery("a", 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(LongPoint.NewExactQuery("a", 1)));
        AssertTrue(q1 is PointRangeQuery && q2 is PointRangeQuery);
        pq1 = (PointRangeQuery)(q1);
        pq2 = (PointRangeQuery)(q2);
        AssertTrue(DummyArrays.Equals(pq1.GetLowerPoint(), pq2.GetLowerPoint()));
        AssertTrue(DummyArrays.Equals(pq1.GetUpperPoint(), pq2.GetUpperPoint()));
        q1 = FloatPoint.NewExactQuery("a", 1000);
        q2 = FloatPoint.NewExactQuery("a", 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(FloatPoint.NewExactQuery("a", 1)));
        AssertTrue(q1 is PointRangeQuery && q2 is PointRangeQuery);
        pq1 = (PointRangeQuery)(q1);
        pq2 = (PointRangeQuery)(q2);
        AssertTrue(DummyArrays.Equals(pq1.GetLowerPoint(), pq2.GetLowerPoint()));
        AssertTrue(DummyArrays.Equals(pq1.GetUpperPoint(), pq2.GetUpperPoint()));
        q1 = DoublePoint.NewExactQuery("a", 1000);
        q2 = DoublePoint.NewExactQuery("a", 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(DoublePoint.NewExactQuery("a", 1)));
        AssertTrue(q1 is PointRangeQuery && q2 is PointRangeQuery);
        pq1 = (PointRangeQuery)(q1);
        pq2 = (PointRangeQuery)(q2);
        AssertTrue(DummyArrays.Equals(pq1.GetLowerPoint(), pq2.GetLowerPoint()));
        AssertTrue(DummyArrays.Equals(pq1.GetUpperPoint(), pq2.GetUpperPoint()));
        byte[] ones = new byte[5];
        DummyArrays.Fill(ones, (byte)(0xff));
        q1 = BinaryPoint.NewExactQuery("a", ones);
        q2 = BinaryPoint.NewExactQuery("a", ones);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        byte[] other = (byte[])ones.Clone();
        other[2] = (byte)(5);
        AssertFalse(q1.Equals(BinaryPoint.NewExactQuery("a", other)));
        AssertTrue(q1 is PointRangeQuery && q2 is PointRangeQuery);
        pq1 = (PointRangeQuery)(q1);
        pq2 = (PointRangeQuery)(q2);
        AssertTrue(DummyArrays.Equals(pq1.GetLowerPoint(), pq2.GetLowerPoint()));
        AssertTrue(DummyArrays.Equals(pq1.GetUpperPoint(), pq2.GetUpperPoint()));
    }

    public virtual void TestPointInSetEquals()
    {
        Query q1, q2;
        q1 = IntPoint.NewSetQuery("a", 0, 1000, 17);
        q2 = IntPoint.NewSetQuery("a", 17, 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(IntPoint.NewSetQuery("a", 1, 17, 1000)));
        AssertFalse(q1.Equals(IntPoint.NewSetQuery("b", 0, 1000, 17)));
        q1 = LongPoint.NewSetQuery("a", 0, 1000, 17);
        q2 = LongPoint.NewSetQuery("a", 17, 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(LongPoint.NewSetQuery("a", 1, 17, 1000)));
        q1 = FloatPoint.NewSetQuery("a", 0, 1000, 17);
        q2 = FloatPoint.NewSetQuery("a", 17, 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(FloatPoint.NewSetQuery("a", 1, 17, 1000)));
        q1 = DoublePoint.NewSetQuery("a", 0, 1000, 17);
        q2 = DoublePoint.NewSetQuery("a", 17, 0, 1000);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        AssertFalse(q1.Equals(DoublePoint.NewSetQuery("a", 1, 17, 1000)));
        byte[] zeros = new byte[5];
        byte[] ones = new byte[5];
        DummyArrays.Fill(ones, (byte)(0xff));
        q1 = BinaryPoint.NewSetQuery("a", new byte[][] { zeros, ones });
        q2 = BinaryPoint.NewSetQuery("a", new byte[][] { zeros, ones });
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
        byte[] other = (byte[])ones.Clone();
        other[2] = (byte)(5);
        AssertFalse(q1.Equals(BinaryPoint.NewSetQuery("a", new byte[][] { zeros, other })));
    }

    public virtual void TestInvalidPointLength()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AnonymousPointRangeQuery("field", new byte[4], new byte[8], 1);
        }));
        AssertEquals("lowerPoint has length=4 but upperPoint has different length=8", e.GetMessage());
    }

    private sealed class AnonymousPointRangeQuery : PointRangeQuery
    {
        public AnonymousPointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims) : base(field, lowerPoint, upperPoint, numDims)
        {
        }

        protected override string ToString(int dimension, byte[] value)
        {
            return "foo";
        }
    }

    public virtual void TestNextUp()
    {
        AssertTrue(DoubleUtils.Compare(0D, DoublePoint.NextUp(-0D)) == 0);
        AssertTrue(DoubleUtils.Compare(double.Epsilon, DoublePoint.NextUp(0D)) == 0);
        AssertTrue(DoubleUtils.Compare(double.PositiveInfinity, DoublePoint.NextUp(double.MaxValue)) == 0);
        AssertTrue(DoubleUtils.Compare(double.PositiveInfinity, DoublePoint.NextUp(double.PositiveInfinity)) == 0);
        AssertTrue(DoubleUtils.Compare(-double.MaxValue, DoublePoint.NextUp(double.NegativeInfinity)) == 0);
        AssertTrue(FloatUtils.Compare(0F, FloatPoint.NextUp(-0F)) == 0);
        AssertTrue(FloatUtils.Compare(float.Epsilon, FloatPoint.NextUp(0F)) == 0);
        AssertTrue(FloatUtils.Compare(float.PositiveInfinity, FloatPoint.NextUp(float.MaxValue)) == 0);
        AssertTrue(FloatUtils.Compare(float.PositiveInfinity, FloatPoint.NextUp(float.PositiveInfinity)) == 0);
        AssertTrue(FloatUtils.Compare(-float.MaxValue, FloatPoint.NextUp(float.NegativeInfinity)) == 0);
    }

    public virtual void TestNextDown()
    {
        AssertTrue(DoubleUtils.Compare(-0D, DoublePoint.NextDown(0D)) == 0);
        AssertTrue(DoubleUtils.Compare(-double.Epsilon, DoublePoint.NextDown(-0D)) == 0);
        AssertTrue(DoubleUtils.Compare(double.NegativeInfinity, DoublePoint.NextDown(-double.MaxValue)) == 0);
        AssertTrue(DoubleUtils.Compare(double.NegativeInfinity, DoublePoint.NextDown(double.NegativeInfinity)) == 0);
        AssertTrue(DoubleUtils.Compare(double.MaxValue, DoublePoint.NextDown(double.PositiveInfinity)) == 0);
        AssertTrue(FloatUtils.Compare(-0F, FloatPoint.NextDown(0F)) == 0);
        AssertTrue(FloatUtils.Compare(-float.Epsilon, FloatPoint.NextDown(-0F)) == 0);
        AssertTrue(FloatUtils.Compare(float.NegativeInfinity, FloatPoint.NextDown(-float.MaxValue)) == 0);
        AssertTrue(FloatUtils.Compare(float.NegativeInfinity, FloatPoint.NextDown(float.NegativeInfinity)) == 0);
        AssertTrue(FloatUtils.Compare(float.MaxValue, FloatPoint.NextDown(float.PositiveInfinity)) == 0);
    }

    [Nightly]
    public virtual void TestInversePointRange()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDims = TestUtil.NextInt(Random(), 1, 3);
        int numDocs = AtLeast(10 * BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE); // we need multiple leaves to enable this
        // optimization
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int[] values = new int[numDims];
            DummyArrays.Fill(values, i);
            doc.Add(new IntPoint("f", values));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        int[] low = new int[numDims];
        int[] high = new int[numDims];
        DummyArrays.Fill(high, numDocs - 2);
        AssertEquals(high[0] - low[0] + 1, searcher.Count(IntPoint.NewRangeQuery("f", low, high)));
        DummyArrays.Fill(low, 1);
        AssertEquals(high[0] - low[0] + 1, searcher.Count(IntPoint.NewRangeQuery("f", low, high)));
        DummyArrays.Fill(high, numDocs - 1);
        AssertEquals(high[0] - low[0] + 1, searcher.Count(IntPoint.NewRangeQuery("f", low, high)));
        DummyArrays.Fill(low, BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE + 1);
        AssertEquals(high[0] - low[0] + 1, searcher.Count(IntPoint.NewRangeQuery("f", low, high)));
        DummyArrays.Fill(high, numDocs - BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        AssertEquals(high[0] - low[0] + 1, searcher.Count(IntPoint.NewRangeQuery("f", low, high)));
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestRangeQueryOptimizesRewrites()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int numDims = RandomIntValue(1, PointValues.MAX_INDEX_DIMENSIONS);
        int[] point = new int[numDims];
        int[] lower = new int[numDims];
        int[] upper = new int[numDims];
        for (int i = 0; i < numDims; i++)
        {
            point[i] = RandomIntValue(1, 10);
            lower[i] = point[i] - RandomIntValue(0, 5);
            upper[i] = point[i] + RandomIntValue(0, 5);
        }

        // Should rewrite to match all docs query if fully contained
        w.AddDocument(ListUtils.Of<IndexableField>(new IntPoint("field", point), new SortedNumericDocValuesField("field", 1)));
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = IntPoint.NewRangeQuery("field", lower, upper);
        Query rewritten = searcher.Rewrite(query);
        AssertTrue("Expected MatchAllDocsQuery, but got [" + rewritten.GetType().GetName() + "]", rewritten is MatchAllDocsQuery);
        AssertEquals(1, searcher.Count(query));
        // Should rewrite to FieldExistsQuery if fully contained but not all docs have values
        w.AddDocument(new Lucene.Document.Document());
        w.ForceMerge(1);
        reader.Dispose();
        reader = w.GetReader();
        searcher = new IndexSearcher(reader);
        rewritten = searcher.Rewrite(query);
        AssertTrue("Expected FieldExistsQuery, but got [" + rewritten.GetType().GetName() + "]", rewritten is FieldExistsQuery);
        AssertEquals(1, searcher.Count(query));
        // Should fallback to MatchNoDocsQuery if no docs have values
        for (int i = 0; i < numDims; i++)
        {
            lower[i] = point[i] - 3;
            upper[i] = point[i] - 2;
        }

        query = IntPoint.NewRangeQuery("field", lower, upper);
        rewritten = searcher.Rewrite(query);
        AssertTrue("Expected MatchNoDocsQuery, but got [" + rewritten.GetType().GetName() + "]", rewritten is MatchNoDocsQuery);
        AssertEquals(0, searcher.Count(query));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRangeQuerySkipsNonMatchingSegments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("field", 2));
        doc.Add(new IntPoint("field2d", 1, 3));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = IntPoint.NewRangeQuery("field", 0, 1);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = IntPoint.NewRangeQuery("field", 3, 4);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = IntPoint.NewRangeQuery("field2d", new int[] { 0, 0 }, new int[] { 2, 2 });
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = IntPoint.NewRangeQuery("field2d", new int[] { 2, 2 }, new int[] { 4, 4 });
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointInSetQuerySkipsNonMatchingSegments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("field", 10));
        doc.Add(new IntPoint("field2d", 10, 10));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = IntPoint.NewSetQuery("field", 1, 3, 5);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = IntPoint.NewSetQuery("field", 11, 13, 15);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = IntPoint.NewSetQuery("field", 5, 10, 15);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNotNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = NewMultiDimIntSetQuery("field2d", 2, 5, 5);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = NewMultiDimIntSetQuery("field2d", 2, 15, 15);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNull(weight.ScorerSupplier(reader.Leaves()[0]));
        query = NewMultiDimIntSetQuery("field2d", 2, 10, 10);
        weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE_NO_SCORES, 1F);
        AssertNotNull(weight.ScorerSupplier(reader.Leaves()[0]));
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOutOfOrderValuesInPointInSetQuery()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AnonymousPointInSetQuery2("foo", 1, 1, new AnonymousStream2());
        }));
        AssertEquals("values are out of order: saw [2] before [1]", expected.GetMessage());
    }

    public void TestRamBytesUsedIncludesBoundsArrays()
    {
        // The constructor allocates lowerPoint/upperPoint and retains them for the whole
        // lifetime of the query (scorerSupplier uses them for a per-segment pre-check).
        // Both must contribute to ramBytesUsed().
        PointInSetQuery q = (PointInSetQuery)BinaryPoint.NewSetQuery("f", new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        AssertNotNull(q.lowerPoint);
        AssertNotNull(q.upperPoint);
        long expected = RamUsageEstimator.ShallowSizeOfInstance(typeof(PointInSetQuery)) + RamUsageEstimator.SizeOfObject(q.field) + RamUsageEstimator.SizeOfObject(q.sortedPackedPoints) + RamUsageEstimator.SizeOfObject(q.lowerPoint) + RamUsageEstimator.SizeOfObject(q.upperPoint);
        AssertEquals(expected, q.RamBytesUsed());
    }

    public void TestRamBytesUsedMatchesActualWithinTolerance()
    {
        // Independent cross-check against a full object-graph walk; guards against the
        // case where the byte-exact test and the implementation drift together.
        // Mirrors TestTermInSetQuery#testRamBytesUsed (many entries, 5% margin).
        int numPoints = 10000 + Random().NextInt(1000);
        byte[][] values = new byte[numPoints][];
        for (int i = 0; i < numPoints; i++)
        {
            values[i] = new byte[8];
            Random().NextBytes(values[i]);
        }

        PointInSetQuery query = (PointInSetQuery)BinaryPoint.NewSetQuery("f", values);
        long actualRamBytesUsed = RamUsageTester.RamUsed(query);
        long expectedRamBytesUsed = query.RamBytesUsed();
        // error margin within 5%
        AssertEquals((double)expectedRamBytesUsed, (double)actualRamBytesUsed, actualRamBytesUsed / 20.0D);
    }

    private sealed class AnonymousPointInSetQuery2 : PointInSetQuery
    {
        public AnonymousPointInSetQuery2(string field, int numDims, int bytesPerDim, Stream packedPoints) : base(field, numDims, bytesPerDim, packedPoints)
        {
        }

        protected override string ToString(byte[] point)
        {
            return DummyArrays.ToString(point);
        }
    }

    private sealed class AnonymousStream2 : PointInSetQuery.Stream
    {
        private readonly BytesRef[] values = new[]
        {
            NewBytesRef(new byte[] { 2 }),
            NewBytesRef(new byte[] { 1 })
        };
        internal int index = 0;
        public override BytesRef Next()
        {
            return index < values.Length ? values[index++] : null;
        }
    }
}