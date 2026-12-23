using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Codecs.Lucene104;
using Lucene.Document;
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
/// <summary>
/// Tests the {@code intoBitSet()} bulk path of {@link DocValuesRangeIterator} over single-valued
/// numeric doc values, including YES, YES_IF_PRESENT, and MAYBE block states.
/// </summary>
public class TestDocValuesRangeIteratorIntoBitSet : BaseDocValuesSkipperTests
{
    // Use enough docs to span at least 4 skip blocks (default skip block size = 4096 docs).
    private static readonly int DOC_COUNT = 4096 * 4;

    private Lucene.Store.Directory dir;
    private DirectoryReader reader;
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
            values[i] = i % 100; // deterministic: 0..99 repeating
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
        DocIdSetIterator iter = ((ConstantScoreScorerSupplier)ss).GetEnumerator(long.MaxValue);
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
        DocIdSetIterator iter = ((ConstantScoreScorerSupplier)ss).GetEnumerator(long.MaxValue);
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
        Query both = new BooleanQuery.Builder().Add(ageOnly, BooleanClause.Occur.FILTER).Add(scoreOnly, BooleanClause.Occur.FILTER).Build();

        AssertEquals("Multi-field count must match linear scan", expectedBoth, searcher.Count(both));
        AssertTrue("Conjunction must be <= age-only count", searcher.Count(both) <= searcher.Count(ageOnly));
        AssertTrue("Conjunction must be <= score-only count", searcher.Count(both) <= searcher.Count(scoreOnly));
    }

    public virtual void TestResultsAreRepeatable()
    {
        Query q = new BooleanQuery.Builder().Add(SortedNumericDocValuesField.NewSlowRangeQuery("age", 20, 40), BooleanClause.Occur.FILTER).Add(SortedNumericDocValuesField.NewSlowRangeQuery("score", 100, 500), BooleanClause.Occur.FILTER).Build();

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
        Query ageQ = SortedNumericDocValuesField.NewSlowRangeQuery("age", 0, 99); // matches all
        Query scoreQ = SortedNumericDocValuesField.NewSlowRangeQuery("score", 0, 0); // very restrictive

        int expectedScore0 = 0;
        for (int i = 0; i < DOC_COUNT; i++)
        {
            if ((i * 7L) % 1000 == 0)
                expectedScore0++;
        }

        Query combined = new BooleanQuery.Builder().Add(ageQ, BooleanClause.Occur.FILTER).Add(scoreQ, BooleanClause.Occur.FILTER).Build();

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
            using (DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetMatchesLinearScan(r);
            }
        }
    }

    private void DoTestIntoBitSetMatchesLinearScan(DirectoryReader r)
    {
        LeafReaderContext ctx = r.Leaves()[0];
        int maxDoc = ctx.Reader().MaxDoc();
        int windowSize = DenseConjunctionBulkScorer.WINDOW_SIZE; // 4096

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
            using (DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetAllMatchRange(r);
            }
        }
    }

    private void DoTestIntoBitSetAllMatchRange(DirectoryReader r)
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
            using (DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIntoBitSetNoMatchRange(r);
            }
        }
    }

    private void DoTestIntoBitSetNoMatchRange(DirectoryReader r)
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
            using (DirectoryReader sparseReader = DirectoryReader.Open(w))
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
                    AssertFalse("Odd doc " + i + " has no value and must not be set", bitSet.Get(i));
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
            using (DirectoryReader r = DirectoryReader.Open(hugeDir))
            {
                DoTestIterationCorrectness(r);
            }
        }
    }

    private void DoTestIterationCorrectness(DirectoryReader r)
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
            int doc2 = iter.Advance(target);
            AssertEquals("advance(" + target + ") must return the target", target, doc2);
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
                int doc1 = iter.Advance(target);
                AssertEquals("advance(" + target + ") must skip to next match at " + matchDoc, matchDoc, doc1);
                prevDoc = doc1;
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
                AssertTrue("Doc " + expectedDoc + " should be set in bitset", bitSet.Get(expectedDoc));
            }
        }
        // No unexpected docs should be set
        for (int d = bitSet.NextSetBit(0); d != DocIdSetIterator.NO_MORE_DOCS; d = d + 1 < bitSet.Length() ? bitSet.NextSetBit(d + 1) : DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertTrue("Doc " + d + " set in bitset but not in expected", expected.Contains(d));
        }
    }

    /// <summary>
    /// Tests the intoBitSet bulk path for SortedDocValues ordinal ranges. Dense field with values
    /// repeating every 100 docs, queried over an ordinal range that exercises YES, MAYBE, and NO
    /// blocks.
    /// </summary>
    public virtual void TestOrdinalIntoBitSetMatchesLinearScan()
    {
        using (Lucene.Store.Directory ordDir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(ordDir, iwc))
            {
                for (int i = 0; i < DOC_COUNT; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // ordinals = i % 100, deterministic, formatted as zero-padded strings
                    string val = String.Format(Locale.ROOT, "{0:D3}", i % 100);
                    doc.Add(SortedDocValuesField.IndexedField("ord", new BytesRef(val)));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader ordReader = DirectoryReader.Open(ordDir))
            {
                LeafReaderContext ctx = ordReader.Leaves()[0];
                int maxDoc = ctx.Reader().MaxDoc();
                int windowSize = DenseConjunctionBulkScorer.WINDOW_SIZE;

                // Linear scan reference
                FixedBitSet expected = new FixedBitSet(windowSize);
                SortedDocValues refValues = ctx.Reader().GetSortedDocValues("ord");
                for (int d = 0; d < Math.Min(maxDoc, windowSize); d++)
                {
                    if (refValues.AdvanceExact(d))
                    {
                        int ord = refValues.OrdValue();
                        if (ord >= 20 && ord <= 40)
                        {
                            expected.Set(d);
                        }
                    }
                }

                DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("ord");
                SortedDocValues dv = ctx.Reader().GetSortedDocValues("ord");
                AssertNotNull("Field must have a skip index", skipper);

                DocValuesRangeIterator iter = DocValuesRangeIterator.ForOrdinalRange(dv, skipper, 20, 40);
                iter.Approximation().NextDoc();

                FixedBitSet actual = new FixedBitSet(windowSize);
                iter.IntoBitSet(Math.Min(maxDoc, windowSize), actual, 0);

                AssertEquals("Ordinal intoBitSet must match linear scan", expected.Cardinality(), actual.Cardinality());
                FixedBitSet diff = expected.Clone();
                diff.Xor(actual);
                AssertEquals("No bits should differ for ordinal range", 0, diff.Cardinality());
            }
        }
    }

    /// <summary>
    /// Tests that the two-phase iterator is wired for SortedDocValues ordinal ranges with a skip
    /// index.
    /// </summary>
    public virtual void TestOrdinalTwoPhaseIteratorIsWired()
    {
        using (Lucene.Store.Directory ordDir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(ordDir, iwc))
            {
                for (int i = 0; i < 10000; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    string val = String.Format(Locale.ROOT, "{0:D3}", i % 100);
                    doc.Add(SortedDocValuesField.IndexedField("ord", new BytesRef(val)));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader ordReader = DirectoryReader.Open(ordDir))
            {
                LeafReaderContext ctx = ordReader.Leaves()[0];
                Query q = SortedDocValuesField.NewSlowRangeQuery("ord", new BytesRef("020"), new BytesRef("040"), true, true);
                IndexSearcher searcher = new IndexSearcher(ordReader);
                Weight weight = q.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
                ScorerSupplier ss = weight.ScorerSupplier(ctx);
                AssertNotNull("ScorerSupplier must not be null", ss);
                AssertTrue("ScorerSupplier must be a ConstantScoreScorerSupplier", ss is ConstantScoreScorerSupplier);
                DocIdSetIterator iter = ((ConstantScoreScorerSupplier)ss).GetEnumerator(long.MaxValue);
                TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iter);
                AssertTrue("Ordinal range query on single-valued field with skip index must use a" + " DocValuesRangeIterator, but got: " + (twoPhase == null ? iter.GetType() : twoPhase.GetType()).GetSimpleName(), twoPhase is DocValuesRangeIterator);
            }
        }
    }

    /// <summary>
    /// Tests that ordinalRangeIntoBitSet (bulk/fast path) produces the exact same results as per-doc
    /// evaluation (slow path) across random data with various densities, range selectivities, and edge
    /// cases (all-match, no-match, single-doc blocks, boundary docs).
    /// </summary>
    public virtual void TestOrdinalRangeIntoBitSetMatchesPerDocEvaluation()
    {
        Random rng = Random();
        for (int iter = 0; iter < 10; iter++)
        {
            int numDocs = rng.NextInt(4096, 4096 * 5);
            int numUnique = rng.NextInt(10, 500);
            // Random range selectivity in terms of ordinals
            int minOrd = rng.NextInt(0, numUnique / 2);
            int maxOrd = minOrd + rng.NextInt(1, numUnique / 2);

            using (Lucene.Store.Directory dir = NewDirectory())
            {
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        // Use string values so ordinal ordering is deterministic and independent of
                        // byte-value ordering.
                        string val = String.Format(Locale.ROOT, "{0:D5}", i % numUnique);
                        doc.Add(SortedDocValuesField.IndexedField("val", new BytesRef(val)));
                        w.AddDocument(doc);
                    }

                    w.ForceMerge(1);
                }

                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    LeafReaderContext ctx = reader.Leaves()[0];

                    // Slow path: per-doc evaluation via advanceExact + ordValue
                    FixedBitSet expected = new FixedBitSet(numDocs);
                    SortedDocValues slowDv = ctx.Reader().GetSortedDocValues("val");
                    for (int d = 0; d < numDocs; d++)
                    {
                        if (slowDv.AdvanceExact(d))
                        {
                            int ord = slowDv.OrdValue();
                            if (ord >= minOrd && ord <= maxOrd)
                            {
                                expected.Set(d);
                            }
                        }
                    }

                    // Fast path: DocValuesRangeIterator.forOrdinalRange with intoBitSet
                    DocValuesSkipper skipper = ctx.Reader().GetDocValuesSkipper("val");
                    SortedDocValues fastDv = ctx.Reader().GetSortedDocValues("val");
                    AssertNotNull("Field must have a skip index for randomized test", skipper);

                    DocValuesRangeIterator rangeIter = DocValuesRangeIterator.ForOrdinalRange(fastDv, skipper, minOrd, maxOrd);
                    rangeIter.Approximation().NextDoc();

                    FixedBitSet actual = new FixedBitSet(numDocs);
                    rangeIter.IntoBitSet(numDocs, actual, 0);

                    AssertEquals("ordinal intoBitSet must match per-doc evaluation (numDocs=" + numDocs + ", numUnique=" + numUnique + ", ordRange=[" + minOrd + "," + maxOrd + "])", expected, actual);
                }
            }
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

                using (DirectoryReader reader = DirectoryReader.Open(dir))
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

            using (DirectoryReader reader = DirectoryReader.Open(dir))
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
        bool[] delegated = new[] { false };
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
            return++doc < maxDoc ? doc : NO_MORE_DOCS;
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

    public virtual void TestGcdEncodingOverflow()
    {
        int numDocs = 300;
        FixedBitSet expected = new FixedBitSet(numDocs);
        expected.Set(2, 5);

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteGcdEncoding64BitIndex(dir, numDocs);

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                if (Asserts.Enabled && !(reader.Leaves().Count == 1))
                    throw new InvalidOperationException("reader.Leaves().Count==1");
                LeafReaderContext context = reader.Leaves().GetFirst();
                FixedBitSet actualNumeric = new FixedBitSet(numDocs);
                context.Reader().GetNumericDocValues("numeric").RangeIntoBitSet(0, numDocs, -1, 1, actualNumeric, 0);
                AssertEquals(expected, actualNumeric);

                FixedBitSet actualSortedNumeric = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sorted_numeric").RangeIntoBitSet(0, numDocs, -1, 1, actualSortedNumeric, 0);
                AssertEquals(expected, actualSortedNumeric);

                FixedBitSet expectedSparse = new FixedBitSet(numDocs);
                expectedSparse.Set(2);
                expectedSparse.Set(4);
                FixedBitSet actualSparseSortedNumeric = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sparse_sorted_numeric").RangeIntoBitSet(0, numDocs, -1, 1, actualSparseSortedNumeric, 0);
                AssertEquals(expectedSparse, actualSparseSortedNumeric);
            }
        }
    }

    // test bitsPerValue = 64
    public virtual void TestGcdEncoding64BitOpenBounds()
    {
        int numDocs = 300;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteGcdEncoding64BitIndex(dir, numDocs);

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                if (Asserts.Enabled && !(reader.Leaves().Count == 1))
                    throw new InvalidOperationException("reader.Leaves().Count==1");
                LeafReaderContext context = reader.Leaves().GetFirst();

                // open low Bounds
                FixedBitSet expectedOpenLower = new FixedBitSet(numDocs);
                expectedOpenLower.Set(0);
                expectedOpenLower.Set(2);
                FixedBitSet actualNumericOpenLower = new FixedBitSet(numDocs);
                context.Reader().GetNumericDocValues("numeric").RangeIntoBitSet(0, numDocs, long.MinValue, -1, actualNumericOpenLower, 0);
                AssertEquals(expectedOpenLower, actualNumericOpenLower);

                FixedBitSet actualSortedNumericOpenLower = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sorted_numeric").RangeIntoBitSet(0, numDocs, long.MinValue, -1, actualSortedNumericOpenLower, 0);
                AssertEquals(expectedOpenLower, actualSortedNumericOpenLower);

                // open upper Bounds
                FixedBitSet actualSparseSortedNumericOpenLower = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sparse_sorted_numeric").RangeIntoBitSet(0, numDocs, long.MinValue, -1, actualSparseSortedNumericOpenLower, 0);
                AssertEquals(expectedOpenLower, actualSparseSortedNumericOpenLower);

                FixedBitSet expectedNumericOpenUpper = new FixedBitSet(numDocs);
                expectedNumericOpenUpper.Set(1);
                expectedNumericOpenUpper.Set(3, numDocs);
                FixedBitSet actualNumericOpenUpper = new FixedBitSet(numDocs);
                context.Reader().GetNumericDocValues("numeric").RangeIntoBitSet(0, numDocs, 0, long.MaxValue, actualNumericOpenUpper, 0);
                AssertEquals(expectedNumericOpenUpper, actualNumericOpenUpper);

                FixedBitSet expectedSortedNumericOpenUpper = new FixedBitSet(numDocs);
                expectedSortedNumericOpenUpper.Set(0, numDocs);
                FixedBitSet actualSortedNumericOpenUpper = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sorted_numeric").RangeIntoBitSet(0, numDocs, 0, long.MaxValue, actualSortedNumericOpenUpper, 0);
                AssertEquals(expectedSortedNumericOpenUpper, actualSortedNumericOpenUpper);

                FixedBitSet expectedSparseSortedNumericOpenUpper = new FixedBitSet(numDocs);
                for (int docID = 0; docID < numDocs; docID += 2)
                {
                    expectedSparseSortedNumericOpenUpper.Set(docID);
                }

                FixedBitSet actualSparseSortedNumericOpenUpper = new FixedBitSet(numDocs);
                context.Reader().GetSortedNumericDocValues("sparse_sorted_numeric").RangeIntoBitSet(0, numDocs, 0, long.MaxValue, actualSparseSortedNumericOpenUpper, 0);
                AssertEquals(expectedSparseSortedNumericOpenUpper, actualSparseSortedNumericOpenUpper);
            }
        }
    }

    // test bitsPerValue < 64
    public virtual void TestGcdEncodingLessThan64BitOpenBounds()
    {
        int numDocs = 10;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int docID = 0; docID < numDocs; docID++)
                {
                    long positiveValue = 2 + docID * 2;
                    long negativeValue = -20 + docID * 2;
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("positive", positiveValue));
                    doc.Add(new NumericDocValuesField("negative", negativeValue));
                    if (docID % 2 == 0)
                    {
                        doc.Add(new SortedNumericDocValuesField("sparse_positive", positiveValue));
                        doc.Add(new SortedNumericDocValuesField("sparse_positive", positiveValue + 2));
                        doc.Add(new SortedNumericDocValuesField("sparse_negative", negativeValue));
                        doc.Add(new SortedNumericDocValuesField("sparse_negative", negativeValue + 2));
                    }

                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReaderContext context = reader.Leaves().GetFirst();

                FixedBitSet expectedValues = new FixedBitSet(numDocs);
                expectedValues.Set(0, 3);
                FixedBitSet actualValues = new FixedBitSet(numDocs);
                context.Reader().GetNumericDocValues("positive").RangeIntoBitSet(0, numDocs, long.MinValue, 6, actualValues, 0);
                AssertEquals(expectedValues, actualValues);

                expectedValues.Clear();
                actualValues.Clear();
                expectedValues.Set(7, 10);
                context.Reader().GetNumericDocValues("negative").RangeIntoBitSet(0, numDocs, -6, long.MaxValue, actualValues, 0);
                AssertEquals(expectedValues, actualValues);

                expectedValues.Clear();
                actualValues.Clear();
                context.Reader().GetSortedNumericDocValues("sparse_positive").RangeIntoBitSet(0, numDocs, long.MinValue, long.MinValue + 500, actualValues, 0);
                AssertEquals(0, actualValues.Cardinality());

                expectedValues.Clear();
                actualValues.Clear();
                expectedValues.Set(0);
                expectedValues.Set(2);
                expectedValues.Set(4);
                context.Reader().GetSortedNumericDocValues("sparse_positive").RangeIntoBitSet(0, numDocs, long.MinValue, 10, actualValues, 0);
                AssertEquals(expectedValues, actualValues);

                expectedValues.Clear();
                actualValues.Clear();
                expectedValues.Set(6);
                expectedValues.Set(8);
                context.Reader().GetSortedNumericDocValues("sparse_negative").RangeIntoBitSet(0, numDocs, -8, long.MaxValue, actualValues, 0);
                AssertEquals(expectedValues, actualValues);
            }
        }
    }

    private void WriteGcdEncoding64BitIndex(Lucene.Store.Directory dir, int numDocs)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int docID = 0; docID < numDocs; docID++)
            {
                long value = docID switch
                {
                    0 => long.MinValue,
                    1 => long.MaxValue,
                    2 => -1,
                    3 => 0,
                    4 => 1,
                    _ => docID
                };
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("numeric", value));
                doc.Add(new SortedNumericDocValuesField("sorted_numeric", value));
                doc.Add(new SortedNumericDocValuesField("sorted_numeric", 1000 + docID));
                if (docID % 2 == 0)
                {
                    doc.Add(new SortedNumericDocValuesField("sparse_sorted_numeric", value));
                    doc.Add(new SortedNumericDocValuesField("sparse_sorted_numeric", 1000 + docID));
                }

                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }
    }

    public virtual void TestGcdEncodingRangeIntoBitSetRandomized()
    {
        int numDocs = 512 + Random().NextInt(10000);
        foreach (bool dense in new bool[] { true, false })
        {
            foreach (int valueCount in new int[] { 1, 2 })
            {
                foreach (bool includeExtremes in new bool[] { false, true })
                {
                    DoTestGcdEncodingRangeIntoBitSetRandomized(numDocs, dense, valueCount, includeExtremes);
                }
            }
        }
    }

    private void DoTestGcdEncodingRangeIntoBitSetRandomized(int numDocs, bool dense, int valueCount, bool includeExtremes)
    {
        long gcd = Random().NextLong(2, 1000);
        long delta = Random().NextLong(-1_000_000_000, 1_000_000_000);
        long[] extremes = new long[] { long.MinValue, long.MinValue + 1, -1, 0, 1, long.MaxValue - 1, long.MaxValue };
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(new Lucene104Codec());
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                long[][] indexedValues = new long[numDocs][];
                for (int doc = 0; doc < numDocs; doc++)
                {
                    Lucene.Document.Document document = new Lucene.Document.Document();
                    if (dense || Random().NextBoolean())
                    {
                        indexedValues[doc] = new long[valueCount];
                        for (int i = 0; i < valueCount; i++)
                        {
                            long value = delta + gcd * Random().NextInt(10_000);
                            if (includeExtremes && Random().NextBoolean())
                            {
                                value = extremes[Random().NextInt(extremes.Length)];
                            }

                            indexedValues[doc][i] = value;
                            document.Add(SortedNumericDocValuesField.IndexedField("sorted_numeric", value));
                            if (i == 0)
                            {
                                document.Add(NumericDocValuesField.IndexedField("numeric", value));
                            }
                        }
                    }

                    writer.AddDocument(document);
                }

                writer.ForceMerge(1);
                using (DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    var leaf = reader.Leaves().GetFirst().Reader();
                    IList<long[]> ranges = new List<long[]>(ListUtils.Of(new long[] { long.MinValue, long.MinValue }, new long[] { long.MaxValue, long.MaxValue }, new long[] { long.MinValue, long.MinValue + 1 }, new long[] { long.MaxValue - 1, long.MaxValue }, new long[] { long.MinValue, -1 }, new long[] { 1, long.MaxValue }, new long[] { long.MinValue, long.MaxValue }, new long[] { -1, 1 }));
                    int numQueries = 30 + Random().NextInt(20);
                    for (int query = 0; query < numQueries; query++)
                    {
                        long a = delta + Random().NextLong(10000 * gcd);
                        long b = a + Random().NextInt(10000);
                        ranges.Add(new long[] { Math.Min(a, b), Math.Max(a, b) });
                    }

                    foreach (long[] range in ranges)
                    {
                        long min = range[0];
                        long max = range[1];
                        int fromDoc = Random().NextInt(numDocs - 5);
                        int toDoc = Random().NextInt(fromDoc + 1, numDocs);
                        foreach (string field in new string[] { "numeric", "sorted_numeric" })
                        {
                            FixedBitSet expected = new FixedBitSet(toDoc - fromDoc);
                            for (int doc = fromDoc; doc < toDoc; doc++)
                            {
                                if (indexedValues[doc] != null)
                                {
                                    int count = field.Equals("numeric") ? 1 : indexedValues[doc].Length;
                                    for (int i = 0; i < count; i++)
                                    {
                                        long value = indexedValues[doc][i];
                                        if (value >= min && value <= max)
                                        {
                                            expected.Set(doc - fromDoc);
                                        }
                                    }
                                }
                            }

                            FixedBitSet actual = new FixedBitSet(toDoc - fromDoc);
                            if (field.Equals("numeric"))
                            {
                                leaf.GetNumericDocValues(field).RangeIntoBitSet(fromDoc, toDoc, min, max, actual, fromDoc);
                            }
                            else
                            {
                                leaf.GetSortedNumericDocValues(field).RangeIntoBitSet(fromDoc, toDoc, min, max, actual, fromDoc);
                            }

                            AssertEquals(expected, actual);
                        }
                    }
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

            using (DirectoryReader reader = DirectoryReader.Open(dir))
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
}
