using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestSkipBlockRangeIteratorBitSetOperations : BaseDocValuesSkipperTests
{
    // Use enough docs to span at least 4 skip blocks (default skip block size = 4096 docs).
    private static readonly int DOC_COUNT = 4096 * 4;
    private Lucene.Store.Directory dir;
    private Lucene.Index.DirectoryReader reader;
    private IndexSearcher searcher;
    private long[] values;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new Lucene104Codec());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        values = new long[DOC_COUNT];
        for (int i = 0; i < DOC_COUNT; i++)
        {
            // deterministic: 0..99 repeating
            values[i] = i % 100;
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("age", values[i]));
            doc.Add(SortedNumericDocValuesField.IndexedField("multi_age", values[i] - 1000));
            doc.Add(SortedNumericDocValuesField.IndexedField("multi_age", values[i]));
            doc.Add(NumericDocValuesField.IndexedField("score", (i * 7L) % 1000));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        reader = DirectoryReader.Open(w);
        w.Dispose();
        searcher = new IndexSearcher(reader);
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// Verifies that SortedNumericDocValuesRangeQuery wires a DocValuesRangeIterator two-phase when
    /// the field has a skip index and is single-valued.
    /// </summary>
    public virtual void TestTwoPhaseIteratorIsWired()
    {
        LeafReaderContext ctx = reader.Leaves()[0];
        // Use a range that won't be rewritten to MatchAll or MatchNone
        Query q = SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40);
        Weight weight = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        AssertNotNull("ScorerSupplier must not be null", ss);
        AssertTrue("ScorerSupplier must be a ConstantScoreScorerSupplier", ss is ConstantScoreScorerSupplier);
        DocIdSetIterator iter = ((ConstantScoreScorerSupplier)(ss)).GetEnumerator(long.MaxValue);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iter);
        AssertTrue("Range query on single-valued field with skip index must use a DocValuesRangeIterator," + " but got: " + (twoPhase == null ? iter.GetType() : twoPhase.GetType()).GetSimpleName(), twoPhase is DocValuesRangeIterator);
    }

    public virtual void TestMultiValuedTwoPhaseIteratorIsWired()
    {
        LeafReaderContext ctx = reader.Leaves()[0];
        Query q = SortedNumericDocValuesField.NewSlowRangeQuery("multi_age", 20, 40);
        Weight weight = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
        ScorerSupplier ss = weight.ScorerSupplier(ctx);
        AssertNotNull("ScorerSupplier must not be null", ss);
        AssertTrue("ScorerSupplier must be a ConstantScoreScorerSupplier", ss is ConstantScoreScorerSupplier);
        DocIdSetIterator iter = ((ConstantScoreScorerSupplier)(ss)).GetEnumerator(long.MaxValue);
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iter);
        AssertTrue("Range query on multi-valued field with skip index must use a DocValuesRangeIterator," + " but got: " + (twoPhase == null ? iter.GetType() : twoPhase.GetType()).GetSimpleName(), twoPhase is DocValuesRangeIterator);
        AssertEquals(searcher.Count(SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40)), searcher.Count(q));
    }

    public virtual void TestSingleFieldRangeCorrectness()
    {
        // Count expected matches by scanning values[] directly
        int expected = 0;
        foreach (long v in values)
        {
            if (v >= 20 && v <= 40)
                expected++;
        }

        AssertTrue("Should have some matches with controlled data", expected > 0);
        Query q = SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40);
        AssertEquals("Single-field count must match linear scan", expected, searcher.Count(q));
    }

    public virtual void TestMultiFieldRangeCorrectness()
    {
        int expectedBoth = 0;
        for (int i = 0; i < DOC_COUNT; i++)
        {
            long age = values[i];
            long score = (i * 7L) % 1000;
            if (age >= 20 && age <= 40 && score >= 100 && score <= 500)
                expectedBoth++;
        }

        Query ageOnly = SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40);
        Query scoreOnly = SortedNumericDocValuesField.NewSlowRangeQuery("score", 100, 500);
        Query both = new BooleanQuery.Builder().Add(ageOnly, Occur.FILTER).Add(scoreOnly, Occur.FILTER).Build();
        AssertEquals("Multi-field count must match linear scan", expectedBoth, searcher.Count(both));
        AssertTrue("Conjunction must be <= age-only count", searcher.Count(both) <= searcher.Count(ageOnly));
        AssertTrue("Conjunction must be <= score-only count", searcher.Count(both) <= searcher.Count(scoreOnly));
    }

    public virtual void TestResultsAreRepeatable()
    {
        Query q = new BooleanQuery.Builder().Add(SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40), Occur.FILTER).Add(SortedNumericDocValuesField.NewSlowRangeQuery("score", 100, 500), Occur.FILTER).Build();
        int count1 = searcher.Count(q);
        int count2 = searcher.Count(q);
        AssertEquals("Results must be deterministic", count1, count2);
    }

    /// <summary>
    /// Single-field range with a restrictive second clause exercises the single-field bitset path via
    /// DenseConjunctionBulkScorer. Uses a second range query on a different field as the restrictive
    /// clause — MatchAllDocsQuery is not used because BooleanQuery rewrites it away.
    /// </summary>
    public virtual void TestSingleFieldWithRestrictiveSecondClause()
    {
        // age in [20,40] AND score in [0,0]..score=0 only for docs where (i*7)%1000==0, i.e., i=0
        // matches all
        Query ageQ = SortedNumericDocValuesField.NewSlowRangeQuery("age", 0, 99);
        // very restrictive
        Query scoreQ = SortedNumericDocValuesField.NewSlowRangeQuery("score", 0, 0);
        int expectedScore0 = 0;
        for (int i = 0; i < DOC_COUNT; i++)
        {
            if ((i * 7L) % 1000 == 0)
                expectedScore0++;
        }

        Query combined = new BooleanQuery.Builder().Add(ageQ, Occur.FILTER).Add(scoreQ, Occur.FILTER).Build();
        AssertEquals("Should match only docs where score=0", expectedScore0, searcher.Count(combined));
    }

    public virtual void TestIntoBitSetAdvancesWhenUpToIsBlockBoundary()
    {
        long queryMin = 10;
        long queryMax = 20;
        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        DocIdSetIterator approximation = iter.Approximation();
        AssertEquals(0, approximation.NextDoc());
        FixedBitSet bitSet = new FixedBitSet(2048);
        iter.IntoBitSet(128, bitSet, 0);
        AssertEquals("All docs in the YES block must match", 128, bitSet.Cardinality());
        AssertTrue("approximation must skip the NO block that starts at the block boundary, but was " + approximation.DocID(), approximation.DocID() >= 512);
        // Continue filling the bitset in a second window, as DenseConjunctionBulkScorer does.
        iter.IntoBitSet(2048, bitSet, 0);
        FixedBitSet expected = new FixedBitSet(2048);
        values = DocValues(queryMin, queryMax);
        for (int d = values.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS && d < 2048; d = values.NextDoc())
        {
            if (values.LongValue() >= queryMin && values.LongValue() <= queryMax)
            {
                expected.Set(d);
            }
        }

        FixedBitSet diff = expected.Clone();
        diff.AndNot(bitSet);
        AssertEquals("Second intoBitSet window must not miss matching docs", 0, diff.Cardinality());
    }

    /// <summary>
    /// Directly tests intoBitSet() against a linear scan reference.
    /// </summary>
    public virtual void TestIntoBitSetMatchesLinearScan()
    {
        DoTestIntoBitSetMatchesLinearScan(reader);
    }

    /// <summary>
    /// Large-scale version — 100 skip blocks
    /// </summary>
    [Nightly]
    public virtual void TestIntoBitSetMatchesLinearScanHuge()
    {
        using (Lucene.Store.Directory hugeDir = NewDirectory())
        {
            BuildIndex(hugeDir, 4096 * 100);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetMatchesLinearScan(r);
            }
        }
    }

    private void DoTestIntoBitSetMatchesLinearScan(Lucene.Index.DirectoryReader r)
    {
        LeafReaderContext ctx = r.Leaves()[0];
        int maxDoc = ctx.Reader().MaxDoc();
        // 4096
        int windowSize = DenseConjunctionBulkScorer.WINDOW_SIZE;
        FixedBitSet expected = new FixedBitSet(windowSize);
        NumericDocValues refValues = ctx.Reader().GetNumericDocValues("age");
        for (int d = 0; d < Math.Min(maxDoc, windowSize); d++)
        {
            if (refValues.AdvanceExact(d) && refValues.LongValue() >= 20 && refValues.LongValue() <= 40)
            {
                expected.Set(d);
            }
        }

        DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("age");
        NumericDocValues dv = ctx.Reader().GetNumericDocValues("age");
        AssertNotNull("Field must have a skip index", skipper);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(dv, skipper, 20, 40);
        iter.Approximation().NextDoc();
        FixedBitSet actual = new FixedBitSet(windowSize);
        iter.IntoBitSet(Math.Min(maxDoc, windowSize), actual, 0);
        AssertEquals("intoBitSet must set exactly the same bits as linear scan", expected.Cardinality(), actual.Cardinality());
        FixedBitSet diff = expected.Clone();
        diff.Xor(actual);
        AssertEquals("No bits should differ", 0, diff.Cardinality());
    }

    /// <summary>
    /// Tests YES block path — range covers all values, all docs match.
    /// </summary>
    public virtual void TestIntoBitSetAllMatchRange()
    {
        DoTestIntoBitSetAllMatchRange(reader);
    }

    [Nightly]
    public virtual void TestIntoBitSetAllMatchRangeHuge()
    {
        using (Lucene.Store.Directory hugeDir = NewDirectory())
        {
            BuildIndex(hugeDir, 4096 * 100);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetAllMatchRange(r);
            }
        }
    }

    private void DoTestIntoBitSetAllMatchRange(Lucene.Index.DirectoryReader r)
    {
        LeafReaderContext ctx = r.Leaves()[0];
        int maxDoc = ctx.Reader().MaxDoc();
        DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("age");
        NumericDocValues dv = ctx.Reader().GetNumericDocValues("age");
        AssertNotNull(skipper);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(dv, skipper, 0, 99);
        iter.Approximation().NextDoc();
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        iter.IntoBitSet(maxDoc, bitSet, 0);
        AssertEquals("All docs should match range [0,99]", maxDoc, bitSet.Cardinality());
    }

    /// <summary>
    /// Tests NO block path — range matches nothing.
    /// </summary>
    public virtual void TestIntoBitSetNoMatchRange()
    {
        DoTestIntoBitSetNoMatchRange(reader);
    }

    [Nightly]
    public virtual void TestIntoBitSetNoMatchRangeHuge()
    {
        using (Lucene.Store.Directory hugeDir = NewDirectory())
        {
            BuildIndex(hugeDir, 4096 * 100);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetNoMatchRange(r);
            }
        }
    }

    private void DoTestIntoBitSetNoMatchRange(Lucene.Index.DirectoryReader r)
    {
        LeafReaderContext ctx = r.Leaves()[0];
        int maxDoc = ctx.Reader().MaxDoc();
        DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("age");
        NumericDocValues dv = ctx.Reader().GetNumericDocValues("age");
        AssertNotNull(skipper);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(dv, skipper, 200, 300);
        iter.Approximation().NextDoc();
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        iter.IntoBitSet(maxDoc, bitSet, 0);
        AssertEquals("No docs should match out-of-range query", 0, bitSet.Cardinality());
    }

    /// <summary>
    /// Tests YES_IF_PRESENT block path — sparse field, only even docs have a value.
    /// </summary>
    public virtual void TestIntoBitSetSparseField()
    {
        DoTestIntoBitSetSparseField(1000);
    }

    [Nightly]
    public virtual void TestIntoBitSetSparseFieldHuge()
    {
        DoTestIntoBitSetSparseField(4096 * 20);
    }

    private void DoTestIntoBitSetSparseField(int numDocs)
    {
        using (Lucene.Store.Directory sparseDir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(sparseDir, iwc);
            IList<int> expectedDocs = new List<int>();
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (i % 2 == 0)
                {
                    // All values within [20, 40] so blocks are YES_IF_PRESENT (not MAYBE)
                    long val = 20 + (i % 21);
                    doc.Add(NumericDocValuesField.IndexedField("sparse", val));
                    expectedDocs.Add(i);
                }

                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader sparseReader = DirectoryReader.Open(w))
            {
                w.Dispose();
                LeafReaderContext ctx = sparseReader.Leaves()[0];
                DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("sparse");
                NumericDocValues dv = ctx.Reader().GetNumericDocValues("sparse");
                if (skipper == null)
                    return;
                DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(dv, skipper, 20, 40);
                iter.Approximation().NextDoc();
                FixedBitSet bitSet = new FixedBitSet(numDocs);
                iter.IntoBitSet(numDocs, bitSet, 0);
                AssertEquals("Sparse field intoBitSet must match expected count", expectedDocs.Count, bitSet.Cardinality());
                for (int i = 1; i < numDocs; i += 2)
                {
                    AssertFalse("Odd doc " + i + " has no value and must not be set", bitSet[i]);
                }
            }
        }
    }

    /// <summary>
    /// Tests nextDoc() and advance() return the same docs as a linear scan.
    /// </summary>
    public virtual void TestIterationCorrectness()
    {
        DoTestIterationCorrectness(reader);
    }

    [Nightly]
    public virtual void TestIterationCorrectnessHuge()
    {
        using (Lucene.Store.Directory hugeDir = NewDirectory())
        {
            BuildIndex(hugeDir, 4096 * 100);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIterationCorrectness(r);
            }
        }
    }

    private void DoTestIterationCorrectness(Lucene.Index.DirectoryReader r)
    {
        LeafReaderContext ctx = r.Leaves()[0];
        IList<int> expected = new List<int>();
        NumericDocValues refValues = ctx.Reader().GetNumericDocValues("age");
        for (int d = 0; d < ctx.Reader().MaxDoc(); d++)
        {
            if (refValues.AdvanceExact(d) && refValues.LongValue() >= 20 && refValues.LongValue() <= 40)
            {
                expected.Add(d);
            }
        }

        AssertTrue("Test requires some matching docs", expected.Count > 0);
        // Test 1: nextDoc() returns all matching docs in order
        DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("age");
        NumericDocValues dv = ctx.Reader().GetNumericDocValues("age");
        AssertNotNull(skipper);
        DocIdSetIterator iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(dv, skipper, 20, 40));
        IList<int> actual = new List<int>();
        for (int d = iter.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS; d = iter.NextDoc())
        {
            actual.Add(d);
        }

        AssertEquals("nextDoc() must return same docs as expected", expected, actual);
        // Test 2: advance() forward through the iterator with random skips.
        // Uses a single iterator instance and advances forward multiple times,
        // verifying each advance lands on the correct next matching doc.
        skipper = ctx.Reader().GetDocValuesSkipper("age");
        dv = ctx.Reader().GetNumericDocValues("age");
        iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(dv, skipper, 20, 40));
        Random rng = Random();
        int idx = 0;
        while (idx < expected.Count)
        {
            int target = expected[idx];
            int advancedDoc = iter.Advance(target);
            AssertEquals("advance(" + target + ") must return the target", target, advancedDoc);
            // Skip forward by a random amount (1-5 matching docs)
            idx += rng.NextInt(5) + 1;
        }

        // Test 3: advance() to a non-matching doc lands on the next match.
        // Picks random targets between consecutive matches and verifies
        // advance returns the next matching doc after the target.
        skipper = ctx.Reader().GetDocValuesSkipper("age");
        dv = ctx.Reader().GetNumericDocValues("age");
        iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(dv, skipper, 20, 40));
        int prevDoc = -1;
        for (int i = 0; i < expected.Count && i < 20; i++)
        {
            int matchDoc = expected[i];
            if (matchDoc > prevDoc + 1)
            {
                // Target a gap between previous position and this match
                int target = prevDoc + 1 + rng.NextInt(matchDoc - prevDoc - 1);
                int advancedDoc = iter.Advance(target);
                AssertEquals("advance(" + target + ") must skip to next match at " + matchDoc, matchDoc, advancedDoc);
                prevDoc = advancedDoc;
            }
            else
            {
                prevDoc = matchDoc;
            }
        }

        // Test 4: advance() past all docs returns NO_MORE_DOCS
        skipper = ctx.Reader().GetDocValuesSkipper("age");
        dv = ctx.Reader().GetNumericDocValues("age");
        iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(dv, skipper, 20, 40));
        int doc = iter.Advance(ctx.Reader().MaxDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, doc);
    }

    /// <summary>
    /// Helper: builds an index with {@code numDocs} docs, values = i % 100.
    /// </summary>
    private void BuildIndex(Lucene.Store.Directory dir, int numDocs)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NumericDocValuesField.IndexedField("age", i % 100));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }
    }

    /// <summary>
    /// Tests the DocValuesRangeIterator iteration and intoBitSet paths using the fake NumericDocValues
    /// and DocValuesSkipper from BaseDocValuesSkipperTests, which exercises all block types (YES, NO,
    /// MAYBE, YES_IF_PRESENT) across both dense and sparse regions.
    /// </summary>
    public virtual void TestAllBlockTypesWithFakeSkipper()
    {
        long queryMin = 10;
        long queryMax = 20;
        // Collect expected matching docs by brute-force scan (up to 2048, the skipper's range)
        IList<int> expected = new List<int>();
        NumericDocValues refValues = DocValues(queryMin, queryMax);
        for (int d = refValues.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS && d < 2048; d = refValues.NextDoc())
        {
            long v = refValues.LongValue();
            if (v >= queryMin && v <= queryMax)
            {
                expected.Add(d);
            }
        }

        AssertTrue("Should have matching docs", expected.Count > 0);
        // Test nextDoc() through all block types
        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocIdSetIterator iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax));
        IList<int> actual = new List<int>();
        for (int d = iter.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS; d = iter.NextDoc())
        {
            actual.Add(d);
        }

        AssertEquals("Must return same docs across all block types", expected, actual);
        // Test advance() across block types:
        // - advance into YES block (docs 0-127)
        // - advance into NO block, should skip to MAYBE (docs 512+)
        // - advance into MAYBE block
        // - advance into YES_IF_PRESENT block (docs 1024+, sparse)
        // - advance past end
        values = DocValues(queryMin, queryMax);
        skipper = DocValuesSkipper(queryMin, queryMax, true);
        iter = TwoPhaseIterator.AsDocIdSetIterator(DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax));
        // advance into YES block — should land exactly on target
        AssertEquals(50, iter.Advance(50));
        // advance within same YES block
        AssertEquals(100, iter.Advance(100));
        // advance into NO block (128-511) — should skip to first MAYBE match (doc 514)
        int doc = iter.Advance(200);
        AssertTrue("advance(200) should skip NO blocks, got " + doc, doc >= 512);
        AssertTrue("advance(200) result must be in expected", expected.Contains(doc));
        // advance into sparse region (YES_IF_PRESENT, docs 1024+)
        doc = iter.Advance(1024);
        AssertTrue("advance(1024) should find a doc >= 1024, got " + doc, doc >= 1024);
        AssertTrue("advance(1024) result must be in expected", expected.Contains(doc));
        // advance past all docs
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iter.Advance(2048));
        // Test intoBitSet() across all block types
        values = DocValues(queryMin, queryMax);
        skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator rangeIter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        int firstDoc = rangeIter.Approximation().NextDoc();
        FixedBitSet bitSet = new FixedBitSet(2048);
        rangeIter.IntoBitSet(2048, bitSet, 0);
        // All expected docs after firstDoc should be set
        foreach (int expectedDoc in expected)
        {
            if (expectedDoc > firstDoc)
            {
                AssertTrue("Doc " + expectedDoc + " should be set in bitset", bitSet[expectedDoc]);
            }
        }

        // No unexpected docs should be set
        for (int d = bitSet.NextSetBit(0); d != DocIdSetIterator.NO_MORE_DOCS; d = d + 1 < bitSet.Length() ? bitSet.NextSetBit(d + 1) : DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertTrue("Doc " + d + " set in bitset but not in expected", expected.Contains(d));
        }
    }

    /// <summary>
    /// Tests that rangeIntoBitSet (SIMD/fast path) produces the exact same results as per-doc
    /// evaluation (slow path) across random data with various densities and range selectivities.
    /// </summary>
    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluation()
    {
        Random rng = Random();
        for (int iter = 0; iter < 10; iter++)
        {
            int numDocs = rng.NextInt(4096, 4096 * 5);
            long maxValue = rng.NextInt(100, 10000);
            // Random range selectivity
            long rangeMin = rng.NextLong(0, maxValue / 2);
            long rangeMax = rangeMin + rng.NextLong(1, maxValue / 2);
            using (Lucene.Store.Directory dir = NewDirectory())
            {
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(NumericDocValuesField.IndexedField("val", rng.NextLong(0, maxValue)));
                        w.AddDocument(doc);
                    }

                    w.ForceMerge(1);
                }

                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReaderContext ctx = reader.Leaves()[0];
                    // Slow path: per-doc evaluation
                    FixedBitSet expected = new FixedBitSet(numDocs);
                    NumericDocValues slowDv = ctx.Reader().GetNumericDocValues("val");
                    for (int d = 0; d < numDocs; d++)
                    {
                        if (slowDv.AdvanceExact(d))
                        {
                            long v = slowDv.LongValue();
                            if (v >= rangeMin && v <= rangeMax)
                            {
                                expected.Set(d);
                            }
                        }
                    }

                    // Fast path: rangeIntoBitSet
                    FixedBitSet actual = new FixedBitSet(numDocs);
                    NumericDocValues fastDv = ctx.Reader().GetNumericDocValues("val");
                    fastDv.RangeIntoBitSet(0, numDocs, rangeMin, rangeMax, actual, 0);
                    AssertEquals("rangeIntoBitSet must match per-doc evaluation (numDocs=" + numDocs + ", range=[" + rangeMin + "," + rangeMax + "])", expected, actual);
                }
            }
        }
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithDeltaEncoding()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("delta-only encoded range must match decoded evaluation", values, delta + 127, delta + 4097);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithGcdEncoding()
    {
        long[] values = RangeValues(DOC_COUNT, doc => doc * 1_000L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("gcd encoded range must match decoded evaluation", values, 123_456L, 4_567_890L);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithGcdAndDeltaEncoding()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("gcd+delta encoded range must match decoded evaluation", values, delta + 123, delta + 456_789);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWhenGcdRangeFallsBetweenValues()
    {
        long[] values = RangeValues(DOC_COUNT, doc => 10L + doc * 5L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("gcd encoded gap range must match no docs", values, 11, 14);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithOpenLowerBound()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("open Long.MIN_VALUE lower bound must saturate and match all docs up to the upper bound", values, long.MinValue, delta + 127);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithOpenUpperBound()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("open Long.MAX_VALUE upper bound must saturate and match all docs from the lower bound", values, delta + 50L * 100L, long.MaxValue);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithBothOpenBounds()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("fully open range must match every doc", values, long.MinValue, long.MaxValue);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithNegativeEncodedLowerBound()
    {
        // Stored values are non-negative (min == delta), but the query lower bound is below delta so
        // (minValue - delta) is negative even though Math.subtractExact succeeds. This exercises the
        // Math.max(0, encodedMin) clamp.
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("negative encoded lower bound must clamp to 0 and match docs up to the upper bound", values, delta - 50, delta + 100);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithRangeBelowStoredValues()
    {
        // The whole query range is below the stored minimum, so encodedMin > encodedMax after the
        // bound transformation and the SIMD path is skipped without iterating.
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("query range below stored values must match no docs", values, delta - 1_000L, delta - 1L);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithRangeAboveStoredValues()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        long max = delta + (DOC_COUNT - 1L) * 100L;
        AssertRangeIntoBitSetMatchesPerDocEvaluation("query range above stored values must match no docs", values, max + 1L, max + 1_000L);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithFullGcdDeltaRange()
    {
        long delta = 1_000_000L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("full gcd+delta encoded range must match all docs", values, delta, delta + (DOC_COUNT - 1L) * 100L);
    }

    public virtual void TestRangeIntoBitSetMatchesPerDocEvaluationWithSingleGcdDeltaValue()
    {
        long delta = 1_000_000L;
        long value = delta + 123L * 100L;
        long[] values = RangeValues(DOC_COUNT, doc => delta + doc * 100L);
        AssertRangeIntoBitSetMatchesPerDocEvaluation("single gcd+delta encoded value range must match one doc", values, value, value);
    }

    public virtual void TestSortedNumericRangeIntoBitSetDenseFixedCardinality()
    {
        DoTestSortedNumericRangeIntoBitSet(true, true);
    }

    public virtual void TestSortedNumericRangeIntoBitSetDenseVariableCardinality()
    {
        DoTestSortedNumericRangeIntoBitSet(true, false);
    }

    public virtual void TestSortedNumericRangeIntoBitSetSparseFixedCardinality()
    {
        DoTestSortedNumericRangeIntoBitSet(false, true);
    }

    public virtual void TestSortedNumericRangeIntoBitSetSparseVariableCardinality()
    {
        DoTestSortedNumericRangeIntoBitSet(false, false);
    }

    private void DoTestSortedNumericRangeIntoBitSet(bool dense, bool fixedCardinality)
    {
        DoTestSortedNumericRangeIntoBitSet(dense, fixedCardinality, 4);
    }

    public virtual void TestSortedNumericRangeIntoBitSetVaryingCardinality()
    {
        foreach (int cardinality in new int[] { 2, 3, 4, 5, 7, 8 })
        {
            DoTestSortedNumericRangeIntoBitSet(true, true, cardinality);
        }
    }

    private void DoTestSortedNumericRangeIntoBitSet(bool dense, bool fixedCardinality, int fixedCardinalityValue)
    {
        int numDocs = 4096 * 2;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int docID = 0; docID < numDocs; docID++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (dense || docID % 3 != 0)
                    {
                        int valueCount = fixedCardinality ? fixedCardinalityValue : 1 + (docID & 3);
                        long firstValue = (docID * 13L) % 100;
                        for (int i = 0; i < valueCount; i++)
                        {
                            doc.Add(SortedNumericDocValuesField.IndexedField("sn", firstValue + i * 3L));
                        }
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                FixedBitSet expected = new FixedBitSet(numDocs);
                var expectedValues = ctx.Reader().GetSortedNumericDocValues("sn");
                for (int docID = 0; docID < numDocs; docID++)
                {
                    if (expectedValues.AdvanceExact(docID))
                    {
                        for (int i = 0, count = expectedValues.DocValueCount(); i < count; i++)
                        {
                            long value = expectedValues.NextValue();
                            if (value >= 20)
                            {
                                if (value <= 40)
                                {
                                    expected.Set(docID);
                                }

                                break;
                            }
                        }
                    }
                }

                FixedBitSet actual = new FixedBitSet(numDocs);
                ctx.Reader().GetSortedNumericDocValues("sn").RangeIntoBitSet(0, numDocs, 20, 40, actual, 0);
                AssertEquals(expected, actual);
            }
        }
    }

    public virtual void TestSingletonDelegatesRangeIntoBitSet()
    {
        int maxDoc = 100;
        bool[] delegated = new[]
        {
            false
        };
        NumericDocValues spy = new AnonymousNumericDocValues(maxDoc, delegated);
        SortedNumericDocValues singleton = Lucene.Index.DocValues.Singleton(spy);
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        singleton.RangeIntoBitSet(0, maxDoc, 20, 40, bitSet, 0);
        AssertTrue("Expected delegation to NumericDocValues.rangeIntoBitSet", delegated[0]);
        AssertTrue("Expected some bits set", bitSet.Cardinality() > 0);
    }

    private sealed class AnonymousNumericDocValues(int maxDoc, bool[] delegated) : NumericDocValues
    {
        private int doc = -1;
        public override long LongValue()
        {
            return doc;
        }

        public override bool AdvanceExact(int target)
        {
            doc = target;
            return true;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return ++doc < maxDoc ? doc : NO_MORE_DOCS;
        }

        public override int Advance(int target)
        {
            doc = target;
            return doc < maxDoc ? doc : NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            delegated[0] = true;
            base.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }
    }

    /// <summary>
    /// Tests rangeIntoBitSet on GCD-encoded sorted numeric doc values with fixed cardinality.
    /// </summary>
    public virtual void TestSortedNumericGcdEncodedRangeIntoBitSet()
    {
        DoTestSortedNumericGcdRangeIntoBitSet(true, 3, 7, 1_000_000L);
    }

    /// <summary>
    /// Tests rangeIntoBitSet on delta-only encoded sorted numeric doc values.
    /// </summary>
    public virtual void TestSortedNumericDeltaOnlyRangeIntoBitSet()
    {
        DoTestSortedNumericGcdRangeIntoBitSet(true, 2, 1, 1_700_000_000_000L);
    }

    /// <summary>
    /// Tests rangeIntoBitSet on GCD-encoded sparse sorted numeric doc values.
    /// </summary>
    public virtual void TestSortedNumericGcdEncodedSparseRangeIntoBitSet()
    {
        DoTestSortedNumericGcdRangeIntoBitSet(false, 4, 100, 500_000L);
    }

    /// <summary>
    /// Tests rangeIntoBitSet with negative values to exercise saturating shift overflow paths.
    /// </summary>
    public virtual void TestSortedNumericGcdNegativeValuesRangeIntoBitSet()
    {
        DoTestSortedNumericGcdRangeIntoBitSet(true, 3, 7, -1_000_000_000L);
    }

    /// <summary>
    /// Tests rangeIntoBitSet on GCD-encoded sorted numeric with variable cardinality. Exercises the
    /// per-doc fallback loop (rawValues != null, denseFixedCardinality == -1) rather than the
    /// fixed-cardinality scalar fast path.
    /// </summary>
    public virtual void TestSortedNumericGcdVariableCardinalityRangeIntoBitSet()
    {
        int numDocs = 4096 * 2;
        long gcd = 100;
        long offset = 500_000L;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int docID = 0; docID < numDocs; docID++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    long @base = ((docID * 13L) % 100) * gcd + offset;
                    int cardinality = (docID % 3) + 1;
                    for (int i = 0; i < cardinality; i++)
                    {
                        doc.Add(SortedNumericDocValuesField.IndexedField("sn", @base + i * gcd));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                long queryMin = 20 * gcd + offset;
                long queryMax = 40 * gcd + offset;

                FixedBitSet expected = new FixedBitSet(numDocs);
                var expectedValues = ctx.Reader().GetSortedNumericDocValues("sn");
                for (int docID = 0; docID < numDocs; docID++)
                {
                    if (expectedValues.AdvanceExact(docID))
                    {
                        for (int i = 0, count = expectedValues.DocValueCount(); i < count; i++)
                        {
                            long value = expectedValues.NextValue();
                            if (value >= queryMin)
                            {
                                if (value <= queryMax)
                                {
                                    expected.Set(docID);
                                }

                                break;
                            }
                        }
                    }
                }

                FixedBitSet actual = new FixedBitSet(numDocs);
                ctx.Reader().GetSortedNumericDocValues("sn").RangeIntoBitSet(0, numDocs, queryMin, queryMax, actual, 0);
                AssertEquals("GCD sorted numeric variable cardinality", expected, actual);
            }
        }
    }

    /// <summary>
    /// Tests that rangeIntoBitSet correctly handles query bounds that fall between GCD multiples,
    /// exercising the {@code transformGcdBounds} null early-exit (no raw value can match).
    /// </summary>
    public virtual void TestSortedNumericGcdBoundsBetweenMultiplesRangeIntoBitSet()
    {
        int numDocs = 4096 * 2;
        long gcd = 1000;
        long offset = 500_000L;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int docID = 0; docID < numDocs; docID++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    long @base = ((docID * 13L) % 100) * gcd + offset;
                    for (int i = 0; i < 3; i++)
                    {
                        doc.Add(SortedNumericDocValuesField.IndexedField("sn", @base + i * gcd));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                long queryMin = 20 * gcd + offset + 1;
                long queryMax = 21 * gcd + offset - 1;

                FixedBitSet actual = new FixedBitSet(numDocs);
                ctx.Reader().GetSortedNumericDocValues("sn").RangeIntoBitSet(0, numDocs, queryMin, queryMax, actual, 0);
                AssertEquals("GCD bounds between multiples should match zero docs", 0, actual.Cardinality());
            }
        }
    }

    private void DoTestSortedNumericGcdRangeIntoBitSet(bool dense, int cardinality, long gcd, long offset)
    {
        int numDocs = 4096 * 2;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int docID = 0; docID < numDocs; docID++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (dense || docID % 3 != 0)
                    {
                        long @base = ((docID * 13L) % 100) * gcd + offset;
                        for (int i = 0; i < cardinality; i++)
                        {
                            doc.Add(SortedNumericDocValuesField.IndexedField("sn", @base + i * gcd));
                        }
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                long queryMin = 20 * gcd + offset;
                long queryMax = 40 * gcd + offset;

                FixedBitSet expected = new FixedBitSet(numDocs);
                var expectedValues = ctx.Reader().GetSortedNumericDocValues("sn");
                for (int docID = 0; docID < numDocs; docID++)
                {
                    if (expectedValues.AdvanceExact(docID))
                    {
                        for (int i = 0, count = expectedValues.DocValueCount(); i < count; i++)
                        {
                            long value = expectedValues.NextValue();
                            if (value >= queryMin)
                            {
                                if (value <= queryMax)
                                {
                                    expected.Set(docID);
                                }

                                break;
                            }
                        }
                    }
                }

                FixedBitSet actual = new FixedBitSet(numDocs);
                ctx.Reader().GetSortedNumericDocValues("sn").RangeIntoBitSet(0, numDocs, queryMin, queryMax, actual, 0);
                AssertEquals("GCD sorted numeric (dense=" + JavaText.Format(dense) + ", card=" + cardinality + ", gcd=" + gcd + ", offset=" + offset + ")", expected, actual);
            }
        }
    }

    public virtual void TestSortedNumericGcdRangeIntoBitSetRandomized()
    {
        Random rng = Random();
        for (int iter = 0; iter < 10; iter++)
        {
            bool dense = rng.NextBoolean();
            bool variableCardinality = rng.NextBoolean();
            int cardinality = rng.NextInt(1, 6);
            long gcd = rng.NextLong(2, 1000);
            long offset = rng.NextLong(0, 1_000_000_000L);
            int numDocs = rng.NextInt(4096, 4096 * 3);

            using (Lucene.Store.Directory dir = NewDirectory())
            {
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int docID = 0; docID < numDocs; docID++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        if (dense || docID % 3 != 0)
                        {
                            long @base = rng.NextLong(0, 100) * gcd + offset;
                            int docCardinality = variableCardinality ? rng.NextInt(1, 6) : cardinality;
                            for (int i = 0; i < docCardinality; i++)
                            {
                                doc.Add(SortedNumericDocValuesField.IndexedField("sn", @base + i * gcd));
                            }
                        }

                        w.AddDocument(doc);
                    }

                    w.ForceMerge(1);
                }

                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReaderContext ctx = reader.Leaves()[0];
                    long queryMin = rng.NextLong(0, 50) * gcd + offset;
                    long queryMax = rng.NextLong(50, 100) * gcd + offset;
                    if (rng.NextBoolean())
                    {
                        queryMin += rng.NextLong(1, gcd);
                        queryMax -= rng.NextLong(1, gcd);
                    }

                    FixedBitSet expected = new FixedBitSet(numDocs);
                    var expectedValues = ctx.Reader().GetSortedNumericDocValues("sn");
                    for (int docID = 0; docID < numDocs; docID++)
                    {
                        if (expectedValues.AdvanceExact(docID))
                        {
                            for (int i = 0, count = expectedValues.DocValueCount(); i < count; i++)
                            {
                                long value = expectedValues.NextValue();
                                if (value >= queryMin)
                                {
                                    if (value <= queryMax)
                                    {
                                        expected.Set(docID);
                                    }

                                    break;
                                }
                            }
                        }
                    }

                    FixedBitSet actual = new FixedBitSet(numDocs);
                    ctx.Reader().GetSortedNumericDocValues("sn").RangeIntoBitSet(0, numDocs, queryMin, queryMax, actual, 0);
                    AssertEquals("GCD sorted numeric randomized (dense=" + JavaText.Format(dense) + ", card=" + cardinality + ", gcd=" + gcd + ", offset=" + offset + ")", expected, actual);
                }
            }
        }
    }

    private static long[] RangeValues(int numDocs, Func<long, long> valueFunction)
    {
        long[] values = new long[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            values[i] = valueFunction(i);
        }

        return values;
    }

    private void AssertRangeIntoBitSetMatchesPerDocEvaluation(string message, long[] values, long rangeMin, long rangeMax)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                foreach (long value in values)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("val", value));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext ctx = reader.Leaves()[0];
                FixedBitSet expected = new FixedBitSet(values.Length);
                NumericDocValues slowDv = ctx.Reader().GetNumericDocValues("val");
                for (int d = 0; d < values.Length; d++)
                {
                    if (slowDv.AdvanceExact(d))
                    {
                        long value = slowDv.LongValue();
                        if (value >= rangeMin && value <= rangeMax)
                        {
                            expected.Set(d);
                        }
                    }
                }

                FixedBitSet actual = new FixedBitSet(values.Length);
                NumericDocValues fastDv = ctx.Reader().GetNumericDocValues("val");
                fastDv.RangeIntoBitSet(0, values.Length, rangeMin, rangeMax, actual, 0);
                AssertEquals(message, expected, actual);
            }
        }
    }

    /// <summary>
    /// With every doc a candidate, {@code applyMask} must confirm exactly the same docs as {@code
    /// intoBitSet} would set from scratch.
    /// </summary>
    public virtual void TestApplyMaskWithFullCandidateSetMatchesIntoBitSet()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator intoBitSetIter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        intoBitSetIter.Approximation().NextDoc();
        FixedBitSet expected = new FixedBitSet(2048);
        intoBitSetIter.IntoBitSet(2048, expected, 0);

        values = DocValues(queryMin, queryMax);
        skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator maskIter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        maskIter.Approximation().NextDoc();
        FixedBitSet allCandidates = new FixedBitSet(2048);
        allCandidates.Set(0, 2048);
        maskIter.ApplyMask(2048, allCandidates, 0);

        AssertEquals("applyMask with every doc a candidate must match intoBitSet", expected, allCandidates);
    }

    /// <summary>
    /// {@code applyMask} must only ever clear candidate bits, never set new ones.
    /// </summary>
    public virtual void TestApplyMaskNeverSetsBitsOutsideInitialCandidates()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        iter.Approximation().NextDoc();

        Random rng = Random();
        FixedBitSet candidates = new FixedBitSet(2048);
        FixedBitSet originalCandidates = new FixedBitSet(2048);
        for (int d = 0; d < 2048; d++)
        {
            if (rng.NextInt(5) == 0)
            {
                candidates.Set(d);
                originalCandidates.Set(d);
            }
        }

        iter.ApplyMask(2048, candidates, 0);

        FixedBitSet extra = candidates.Clone();
        extra.AndNot(originalCandidates);
        AssertEquals("applyMask must never set a bit that wasn't already a candidate", 0, extra.Cardinality());
    }

    /// <summary>
    /// Directly tests applyMask() against a linear scan restricted to a random candidate set, across
    /// all block types (YES, NO, MAYBE, YES_IF_PRESENT).
    /// </summary>
    public virtual void TestApplyMaskMatchesLinearScanRestrictedToCandidates()
    {
        long queryMin = 10;
        long queryMax = 20;

        Random rng = Random();
        FixedBitSet candidates = new FixedBitSet(2048);
        for (int d = 0; d < 2048; d++)
        {
            if (rng.NextBoolean())
            {
                candidates.Set(d);
            }
        }

        NumericDocValues refValues = DocValues(queryMin, queryMax);
        FixedBitSet expected = new FixedBitSet(2048);
        for (int d = refValues.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS && d < 2048; d = refValues.NextDoc())
        {
            if (candidates.Get(d) && refValues.LongValue() >= queryMin && refValues.LongValue() <= queryMax)
            {
                expected.Set(d);
            }
        }

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        iter.Approximation().NextDoc();

        FixedBitSet actual = candidates.Clone();
        iter.ApplyMask(2048, actual, 0);

        AssertEquals("applyMask must match linear scan restricted to candidates", expected, actual);
    }

    /// <summary>
    /// A YES block means every doc in it matches, so its candidate bits must remain untouched.
    /// </summary>
    public virtual void TestApplyMaskLeavesYesBlockCandidatesSet()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        iter.Approximation().NextDoc();

        // Docs [0, 128) are dense and within [queryMin, queryMax]: a YES block.
        FixedBitSet candidates = new FixedBitSet(2048);
        candidates.Set(0, 128);

        iter.ApplyMask(128, candidates, 0);

        AssertEquals("Every candidate in a YES block must remain set", 128, candidates.Cardinality());
    }

    /// <summary>
    /// A YES_IF_PRESENT block means every doc that has a value matches; applyMask must clear
    /// candidates whose doc has no value while leaving present candidates set.
    /// </summary>
    public virtual void TestApplyMaskClearsAbsentCandidatesInYesIfPresentBlock()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        // Docs [1088, 1152) are sparse (only even docs have a value) but every present value is
        // within [queryMin, queryMax]: a YES_IF_PRESENT block.
        AssertEquals(1088, iter.Approximation().Advance(1088));

        FixedBitSet candidates = new FixedBitSet(2048);
        candidates.Set(1088, 1152);

        iter.ApplyMask(1152, candidates, 0);

        for (int d = 1088; d < 1152; d++)
        {
            if (d % 2 == 0)
            {
                AssertTrue("Present doc " + d + " in a YES_IF_PRESENT block must remain a candidate", candidates.Get(d));
            }
            else
            {
                AssertFalse("Absent doc " + d + " must be cleared", candidates.Get(d));
            }
        }
    }

    /// <summary>
    /// A MAYBE block has no block-level shortcut; applyMask must confirm each candidate doc
    /// individually against the predicate.
    /// </summary>
    public virtual void TestApplyMaskConfirmsIndividualCandidatesInMaybeBlock()
    {
        long queryMin = 10;
        long queryMax = 20;

        // Docs [512, 1024) mix in-range and out-of-range values depending on (d/2)%3: a MAYBE block.
        NumericDocValues refValues = DocValues(queryMin, queryMax);
        FixedBitSet expected = new FixedBitSet(2048);
        for (int d = 512; d < 1024; d++)
        {
            refValues.AdvanceExact(d);
            if (refValues.LongValue() >= queryMin && refValues.LongValue() <= queryMax)
            {
                expected.Set(d);
            }
        }

        AssertTrue("Test requires a genuine mix of matches and non-matches", expected.Cardinality() > 0 && expected.Cardinality() < 512);

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        iter.Approximation().Advance(512);

        FixedBitSet candidates = new FixedBitSet(2048);
        candidates.Set(512, 1024);
        iter.ApplyMask(1024, candidates, 0);

        AssertEquals("applyMask must confirm each candidate individually in a MAYBE block", expected, candidates);
    }

    /// <summary>
    /// When there are no candidates anywhere in the requested range, applyMask must never touch doc
    /// values -- not even to bulk-scan presence for a YES_IF_PRESENT block or evaluate the predicate
    /// for a MAYBE block.
    /// </summary>
    public virtual void TestApplyMaskTouchesNoDocValuesWhenNoCandidates()
    {
        long queryMin = 10;
        long queryMax = 20;

        int[] callCount =new[] { 0 };
        NumericDocValues @delegate = DocValues(queryMin, queryMax);
        NumericDocValues counting = new AnonymousNumericDocValues1(callCount, @delegate);

        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(counting, skipper, queryMin, queryMax);
        // approximation() is the block iterator over the skipper, not `counting`, so positioning it
        // never touches doc values.
        iter.Approximation().NextDoc();
        AssertEquals(0, callCount[0]);

        FixedBitSet noCandidates = new FixedBitSet(2048); // nothing is a candidate anywhere
        iter.ApplyMask(2048, noCandidates, 0);

        AssertEquals("applyMask must not touch doc values when there are no candidates", 0, callCount[0]);
        AssertEquals(0, noCandidates.Cardinality());
    }

    /// <summary>
    /// applyMask must leave the approximation positioned at or beyond upTo, mirroring intoBitSet.
    /// </summary>
    public virtual void TestApplyMaskAdvancesApproximationToUpTo()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);
        DocIdSetIterator approximation = iter.Approximation();
        AssertEquals(0, approximation.NextDoc());

        FixedBitSet candidates = new FixedBitSet(2048);
        candidates.Set(0, 128);
        iter.ApplyMask(128, candidates, 0);

        AssertTrue("approximation must be positioned at or beyond upTo after applyMask, but was " + approximation.DocID(), approximation.DocID() >= 128);
    }

    /// <summary>
    /// Regression test for a leading NO-gap: if the caller has already advanced the approximation past
    /// {@code offset} into a {@code [offset, blockStart)} span that doesn't intersect the query range
    /// at all -- as DenseConjunctionBulkScorer does when a middle clause's block covering windowBase
    /// is a NO block -- applyMask must still clear any candidates sitting in that gap rather than
    /// leaving them untouched because no block ever "lands" on them.
    /// </summary>
    public virtual void TestApplyMaskClearsLeadingNoGap()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);

        // 300 is inside the [256, 512) NO region (values queryMin-1, entirely out of range), so
        // advancing from there jumps straight past it -- exactly what DenseConjunctionBulkScorer's
        // own advance(windowBase) does for a middle clause.
        int windowBase = 300;
        int landedAt = iter.Approximation().Advance(windowBase);
        AssertTrue("test requires advancing from within a NO region to jump forward", landedAt > windowBase);

        FixedBitSet candidates = new FixedBitSet(2048 - windowBase);
        candidates.Set(0, candidates.Length()); // every doc from windowBase onward is a candidate

        iter.ApplyMask(2048, candidates, windowBase);

        for (int d = windowBase; d < landedAt; d++)
        {
            AssertFalse("doc " + d + " is in the leading NO gap and must be cleared", candidates.Get(d - windowBase));
        }
    }

    /// <summary>
    /// Regression test for the degenerate case where the approximation is already positioned at or
    /// beyond {@code upTo} when applyMask is called, because the whole requested window falls inside a
    /// NO gap. The while loop body never runs, so applyMask must still clear every candidate via the
    /// trailing gap check rather than leaving the loop having done nothing.
    /// </summary>
    public virtual void TestApplyMaskWhenApproximationStartsAtOrPastUpTo()
    {
        long queryMin = 10;
        long queryMax = 20;

        NumericDocValues values = DocValues(queryMin, queryMax);
        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(values, skipper, queryMin, queryMax);

        int windowBase = 300;
        int landedAt = iter.Approximation().Advance(windowBase);
        int upTo = windowBase + 50;
        AssertTrue("test requires the approximation to land beyond a small window", landedAt >= upTo);

        FixedBitSet candidates = new FixedBitSet(upTo - windowBase);
        candidates.Set(0, candidates.Length());

        iter.ApplyMask(upTo, candidates, windowBase);

        AssertEquals("the whole window is a NO gap; every candidate must be cleared", 0, candidates.Cardinality());
    }

    /// <summary>
    /// Regression test ensuring the MAYBE branch of applyMask keeps confirming via the bulk (SIMD-
    /// capable) {@link NumericDocValues#rangeIntoBitSet} path instead of falling back to a scalar
    /// per-doc {@code matches()} loop, which would silently lose vectorization once a range clause
    /// becomes a trailing clause in a conjunction rather than the sole/leading clause.
    /// </summary>
    public virtual void TestApplyMaskMaybeBlockUsesVectorizedPath()
    {
        long queryMin = 10;
        long queryMax = 20;

        int[] rangeIntoBitSetCalls =new[] { 0 };
        NumericDocValues @delegate = DocValues(queryMin, queryMax);
        NumericDocValues counting = new AnonymousNumericDocValues2(@delegate, rangeIntoBitSetCalls);

        DocValuesSkipper skipper = DocValuesSkipper(queryMin, queryMax, true);
        DocValuesRangeIterator iter = DocValuesRangeIterator.ForRange(counting, skipper, queryMin, queryMax);
        // Docs [512, 1024) mix in-range and out-of-range values: a MAYBE region.
        iter.Approximation().Advance(512);

        FixedBitSet candidates = new FixedBitSet(2048);
        candidates.Set(512, 1024);

        iter.ApplyMask(1024, candidates, 0);

        AssertTrue("MAYBE block confirmation must use the vectorized rangeIntoBitSet path, not a scalar" + " per-doc fallback", rangeIntoBitSetCalls[0] > 0);
    }

    /// <summary>
    /// Randomized end-to-end check on a real index: applyMask must match per-doc evaluation restricted
    /// to a random candidate set, across random data and range selectivities.
    /// </summary>
    public virtual void TestApplyMaskMatchesPerDocEvaluationOnRealIndex()
    {
        Random rng = Random();
        for (int iter = 0; iter < 10; iter++)
        {
            int numDocs = rng.NextInt(4096, 4096 * 3);
            long maxValue = rng.NextInt(100, 10000);
            long rangeMin = rng.NextLong(0, maxValue / 2);
            long rangeMax = rangeMin + rng.NextLong(1, maxValue / 2);

            using (Lucene.Store.Directory dir = NewDirectory())
            {
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
                long[] values = new long[numDocs];
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        values[i] = rng.NextLong(0, maxValue);
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(NumericDocValuesField.IndexedField("val", values[i]));
                        w.AddDocument(doc);
                    }

                    w.ForceMerge(1);
                }

                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReaderContext ctx = reader.Leaves()[0];
                    DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("val");
                    AssertNotNull("Field must have a skip index", skipper);

                    FixedBitSet candidates = new FixedBitSet(numDocs);
                    for (int d = 0; d < numDocs; d++)
                    {
                        if (rng.NextInt(3) != 0)
                        {
                            candidates.Set(d);
                        }
                    }

                    FixedBitSet expected = candidates.Clone();
                    for (int d = 0; d < numDocs; d++)
                    {
                        if (expected.Get(d) && (values[d] < rangeMin || values[d] > rangeMax))
                        {
                            expected.Clear(d);
                        }
                    }

                    NumericDocValues dv = ctx.Reader().GetNumericDocValues("val");
                    DocValuesRangeIterator rangeIter = DocValuesRangeIterator.ForRange(dv, skipper, rangeMin, rangeMax);
                    rangeIter.Approximation().NextDoc();

                    FixedBitSet actual = candidates.Clone();
                    rangeIter.ApplyMask(numDocs, actual, 0);

                    AssertEquals("applyMask must match per-doc evaluation restricted to candidates (numDocs=" + numDocs + ", range=[" + rangeMin + "," + rangeMax + "])", expected, actual);
                }
            }
        }
    }

    private sealed class AnonymousNumericDocValues1(int[] callCount, NumericDocValues @delegate) : NumericDocValues
    {
        public override long LongValue()
        {
            callCount[0]++;
            return @delegate.LongValue();
        }

        public override bool AdvanceExact(int target)
        {
            callCount[0]++;
            return @delegate.AdvanceExact(target);
        }

        public override int DocID()
        {
            return @delegate.DocID();
        }

        public override int NextDoc()
        {
            callCount[0]++;
            return @delegate.NextDoc();
        }

        public override int Advance(int target)
        {
            callCount[0]++;
            return @delegate.Advance(target);
        }

        public override long Cost()
        {
            return @delegate.Cost();
        }
    }

    private sealed class AnonymousNumericDocValues2(NumericDocValues @delegate, int[] rangeIntoBitSetCalls) : NumericDocValues
    {
        public override long LongValue()
        {
            return @delegate.LongValue();
        }

        public override bool AdvanceExact(int target)
        {
            return @delegate.AdvanceExact(target);
        }

        public override int DocID()
        {
            return @delegate.DocID();
        }

        public override int NextDoc()
        {
            return @delegate.NextDoc();
        }

        public override int Advance(int target)
        {
            return @delegate.Advance(target);
        }

        public override long Cost()
        {
            return @delegate.Cost();
        }

        public override void RangeIntoBitSet(int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
        {
            rangeIntoBitSetCalls[0]++;
            base.RangeIntoBitSet(fromDoc, toDoc, minValue, maxValue, bitSet, offset);
        }
    }
}