using Lucene.Codecs;
using Lucene.Codecs.Lucene90;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestDocValuesQueries : LuceneTestCaseJupiter
{
    private Codec GetCodec(Random random)
    {
        // small interval size to test with many intervals
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(random.NextInt(4, 16)));
    }

    private Codec GetCodec(int skipIntervalSize)
    {
        // small interval size to test with many intervals
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(skipIntervalSize));
    }

    [Test]
    public virtual void TestDuelPointRangeSortedNumericRangeQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, true, 1, false);
    }

    [Test]
    public virtual void TestDuelPointRangeSortedNumericRangeWithSlipperQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, true, 1, true);
    }

    [Test]
    public virtual void TestDuelPointRangeMultivaluedSortedNumericRangeQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, true, 3, false);
    }

    [Test]
    public virtual void TestDuelPointRangeMultivaluedSortedNumericRangeWithSkipperQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, true, 3, true);
    }

    [Test]
    public virtual void TestDuelPointRangeNumericRangeQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, false, 1, false);
    }

    [Test]
    public virtual void TestDuelPointRangeNumericRangeWithSkipperQuery(Random random)
    {
        DoTestDuelPointRangeNumericRangeQuery(random, false, 1, true);
    }

    [Test]
    public virtual void TestDuelPointNumericSortedWithSkipperRangeQuery(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, random.NextBoolean())));
        RandomIndexWriter iw = new RandomIndexWriter(random, dir, config);
        int numDocs = AtLeast(1000);
        RandomLongValues values = RandomLongValues.Random(random);
        long[] inputValues = new long[numDocs];
        int[] valueCounts = new int[numDocs];
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            long value = inputValues[i] = values.NextValue();
            valueCounts[i] = 1;
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(NumericDocValuesField.IndexedField("dv", value));
            doc.Add(new LongPoint("idx", value));
            iw.AddDocument(doc);
        }

        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);
        iw.Dispose();
        for (int i = 0; i < 100; ++i)
        {
            RandomLongValues.Bounds bounds = values.NextBound();
            long min = bounds.Min();
            long max = bounds.Max();
            Query q1 = LongPoint.NewRangeQuery("idx", min, max);
            Query q2 = NumericDocValuesField.NewSlowRangeQuery("dv", min, max);
            HashSet<int> expected = MatchesFromArray(reader, inputValues, valueCounts, min, max, true, true);
            AssertSameMatches(searcher, q1, q2, false, expected);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void DoTestDuelPointRangeNumericRangeQuery(Random random, bool sortedNumeric, int maxValuesPerDoc, bool skypper)
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw;
            if (sortedNumeric || random.NextBoolean())
            {
                iw = new RandomIndexWriter(random, dir);
            }
            else
            {
                Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
                config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, random.NextBoolean())));
                iw = new RandomIndexWriter(random, dir, config);
            }

            int numDocs = AtLeast(500);
            RandomLongValues values = RandomLongValues.Random(random);
            int minValuesPerDoc = random.NextBoolean() ? 1 : 0;
            long[] inputValues = new long[numDocs * maxValuesPerDoc];
            int[] valueCounts = new int[numDocs];
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                int numValues = TestUtil.NextInt(random, minValuesPerDoc, maxValuesPerDoc);
                valueCounts[i] = numValues;
                doc.Add(new NumericDocValuesField("id", i));
                for (int j = 0; j < numValues; ++j)
                {
                    long value = values.NextValue();
                    inputValues[i * maxValuesPerDoc + j] = value;
                    if (sortedNumeric)
                    {
                        if (skypper)
                        {
                            doc.Add(SortedNumericDocValuesField.IndexedField("dv", value));
                        }
                        else
                        {
                            doc.Add(new SortedNumericDocValuesField("dv", value));
                        }
                    }
                    else
                    {
                        if (skypper)
                        {
                            doc.Add(NumericDocValuesField.IndexedField("dv", value));
                        }
                        else
                        {
                            doc.Add(new NumericDocValuesField("dv", value));
                        }
                    }

                    doc.Add(new LongPoint("idx", value));
                }

                iw.AddDocument(doc);
            }

            if (random.NextBoolean())
            {
                iw.DeleteDocuments(LongPoint.NewRangeQuery("idx", 0L, 10L));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader, false);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                RandomLongValues.Bounds bounds = values.NextBound();
                long min = bounds.Min();
                long max = bounds.Max();
                Query q1 = LongPoint.NewRangeQuery("idx", min, max);
                Query q2;
                if (sortedNumeric)
                {
                    q2 = SortedNumericDocValuesField.NewSlowRangeQuery("dv", min, max);
                }
                else
                {
                    q2 = NumericDocValuesField.NewSlowRangeQuery("dv", min, max);
                }

                HashSet<int> expected = MatchesFromArray(reader, inputValues, valueCounts, min, max, true, true);

                AssertSameMatches(searcher, q1, q2, false, expected);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private void DoTestDuelPointRangeSortedRangeQuery(Random random, bool sortedSet, int maxValuesPerDoc, bool skypper)
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw;
            if (sortedSet || random.NextBoolean())
            {
                iw = new RandomIndexWriter(random, dir);
            }
            else
            {
                Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
                config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.STRING, random.NextBoolean())));
                iw = new RandomIndexWriter(random, dir, config);
            }

            int numDocs = AtLeast(100);
            RandomLongValues values = RandomLongValues.Random(random);
            long[] inputValues = new long[numDocs * maxValuesPerDoc];
            int[] valueCounts = new int[numDocs];
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                int numValues = TestUtil.NextInt(random, 0, maxValuesPerDoc);
                valueCounts[i] = numValues;
                doc.Add(new NumericDocValuesField("id", i));
                for (int j = 0; j < numValues; ++j)
                {
                    long value = values.NextValue();
                    inputValues[i * maxValuesPerDoc + j] = value;
                    byte[] encoded = new byte[sizeof(long) ];
                    LongPoint.EncodeDimension(value, encoded, 0);
                    if (sortedSet)
                    {
                        if (skypper)
                        {
                            doc.Add(SortedSetDocValuesField.IndexedField("dv", NewBytesRef(encoded)));
                        }
                        else
                        {
                            doc.Add(new SortedSetDocValuesField("dv", NewBytesRef(encoded)));
                        }
                    }
                    else
                    {
                        if (skypper)
                        {
                            doc.Add(SortedDocValuesField.IndexedField("dv", NewBytesRef(encoded)));
                        }
                        else
                        {
                            doc.Add(new SortedDocValuesField("dv", NewBytesRef(encoded)));
                        }
                    }

                    doc.Add(new LongPoint("idx", value));
                }

                iw.AddDocument(doc);
            }

            if (random.NextBoolean())
            {
                iw.DeleteDocuments(LongPoint.NewRangeQuery("idx", 0L, 10L));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader, false);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                RandomLongValues.Bounds bounds = values.NextBound();
                long min = bounds.Min();
                long max = bounds.Max();
                byte[] encodedMin = new byte[sizeof(long) ];
                byte[] encodedMax = new byte[sizeof(long) ];
                LongPoint.EncodeDimension(min, encodedMin, 0);
                LongPoint.EncodeDimension(max, encodedMax, 0);
                bool includeMin = true;
                bool includeMax = true;
                if (min != long.MaxValue && random.NextBoolean())
                {
                    includeMin = false;
                    min++;
                }

                if (max != long.MinValue && random.NextBoolean())
                {
                    includeMax = false;
                    max--;
                }

                Query q1 = LongPoint.NewRangeQuery("idx", min, max);
                Query q2;
                if (sortedSet)
                {
                    q2 = SortedSetDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && random.NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && random.NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
                }
                else
                {
                    q2 = SortedDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && random.NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && random.NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
                }

                HashSet<int> expected = MatchesFromArray(reader, inputValues, valueCounts, min, max, true, true);

                AssertSameMatches(searcher, q1, q2, false, expected);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    [Test]
    public virtual void TestDuelPointRangeSortedSetRangeQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, true, 1, false);
    }

    [Test]
    public virtual void TestDuelPointRangeSortedSetRangeSkipperQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, true, 1, true);
    }

    [Test]
    public virtual void TestDuelPointRangeMultivaluedSortedSetRangeQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, true, 3, false);
    }

    [Test]
    public virtual void TestDuelPointRangeMultivaluedSortedSetRangeSkipperQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, true, 3, true);
    }

    [Test]
    public virtual void TestSortedSetRangeQueryUsesTwoPhaseRangeIteratorWithSkipper()
    {
        AssertSortedSetRangeQueryUsesTwoPhaseRangeIteratorWithSkipper(false);
        AssertSortedSetRangeQueryUsesTwoPhaseRangeIteratorWithSkipper(true);
    }

    private void AssertSortedSetRangeQueryUsesTwoPhaseRangeIteratorWithSkipper(bool multiValued)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(8));
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config))
            {
                for (int i = 0; i < 512; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    AddSortedSetValue(doc, i % 100);
                    if (multiValued)
                    {
                        AddSortedSetValue(doc, 100 + (i % 100));
                    }

                    iw.AddDocument(doc);
                }

                iw.ForceMerge(1);
                using (IndexReader reader = DirectoryReader.Open(iw))
                {
                    IndexSearcher searcher = NewSearcher(reader, false);
                    byte[] encodedMin = new byte[sizeof(long) ];
                    byte[] encodedMax = new byte[sizeof(long) ];
                    LongPoint.EncodeDimension(20, encodedMin, 0);
                    LongPoint.EncodeDimension(40, encodedMax, 0);
                    Query query = SortedSetDocValuesField.NewSlowRangeQuery("dv", NewBytesRef(encodedMin), NewBytesRef(encodedMax), true, true);
                    LeafReaderContext leaf = reader.Leaves()[0];
                    AssertSame(query, searcher.Rewrite(query));
                    AssertNull(leaf.Reader().GetMetaData().sort);
                    AssertNotNull(leaf.Reader().GetDocValuesSkipper("dv"));
                    AssertEquals(multiValued == false, DocValues.UnwrapSingleton(DocValues.GetSortedSet(leaf.Reader(), "dv")) != null);
                    Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
                    ScorerSupplier scorerSupplier = weight.ScorerSupplier(leaf);
                    AssertNotNull(scorerSupplier);
                    AssertTrue(scorerSupplier.GetType().GetName(), scorerSupplier is ConstantScoreScorerSupplier);
                    DocIdSetIterator iterator = ((ConstantScoreScorerSupplier)(scorerSupplier)).GetEnumerator(long.MaxValue);
                    // The skipper route exposes a two-phase DocValuesRangeIterator whose intoBitSet
                    // bulk-evaluates skip blocks, rather than a per-doc plain iterator.
                    TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(iterator);
                    AssertNotNull(iterator.GetType().GetName(), twoPhase);
                    AssertTrue(twoPhase.GetType().GetName(), twoPhase is DocValuesRangeIterator);
                }
            }
        }
    }

    private void AddSortedSetValue(Lucene.Document.Document doc, long value)
    {
        byte[] encoded = new byte[sizeof(long) ];
        LongPoint.EncodeDimension(value, encoded, 0);
        doc.Add(SortedSetDocValuesField.IndexedField("dv", NewBytesRef(encoded)));
    }

    [Test]
    public virtual void TestDuelPointRangeSortedRangeQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, false, 1, false);
    }

    [Test]
    public virtual void TestDuelPointRangeSortedRangeSkipperQuery(Random random)
    {
        DoTestDuelPointRangeSortedRangeQuery(random, false, 1, true);
    }

    [Test]
    public virtual void TestDuelPointSortedSetSortedWithSkipperRangeQuery(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.STRING, random.NextBoolean())));
        RandomIndexWriter iw = new RandomIndexWriter(random, dir, config);
        int numDocs = AtLeast(1000);
        RandomLongValues values = RandomLongValues.Random(random);
        long[] inputValues = new long[numDocs];
        int[] valueCounts = new int[numDocs];
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            long value = inputValues[i] = values.NextValue();
            valueCounts[i] = 1;
            doc.Add(new NumericDocValuesField("id", i));
            byte[] encoded = new byte[sizeof(long) ];
            LongPoint.EncodeDimension(value, encoded, 0);
            doc.Add(SortedDocValuesField.IndexedField("dv", NewBytesRef(encoded)));
            doc.Add(new LongPoint("idx", value));
            iw.AddDocument(doc);
        }

        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);
        iw.Dispose();
        for (int i = 0; i < 100; ++i)
        {
            RandomLongValues.Bounds bounds = values.NextBound();
            long min = bounds.Min();
            long max = bounds.Max();
            byte[] encodedMin = new byte[sizeof(long) ];
            byte[] encodedMax = new byte[sizeof(long) ];
            LongPoint.EncodeDimension(min, encodedMin, 0);
            LongPoint.EncodeDimension(max, encodedMax, 0);
            bool includeMin = true;
            bool includeMax = true;
            if (min != long.MaxValue && random.NextBoolean())
            {
                includeMin = false;
                min++;
            }

            if (max != long.MinValue && random.NextBoolean())
            {
                includeMax = false;
                max--;
            }

            Query q1 = LongPoint.NewRangeQuery("idx", min, max);
            Query q2 = SortedDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && random.NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && random.NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
            HashSet<int> expected = MatchesFromArray(reader, inputValues, valueCounts, min, max, true, true);
            AssertSameMatches(searcher, q1, q2, false, expected);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        AssertSameMatches(searcher, q1, q2, scores, null);
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores, HashSet<int> expected)
    {
        AssertSameMatchesWithoutScores(searcher, q1, q2, expected);
        int maxDoc = Math.Max(1, searcher.GetIndexReader().MaxDoc());
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        AssertEquals(td1.totalHits.value, td2.totalHits.value);
        if (expected != null)
        {
            AssertEquals(q1.ToString(), expected.Count, td1.scoreDocs.Length);
        }

        for (int i = 0; i < td1.scoreDocs.Length; ++i)
        {
            if (expected != null)
            {
                AssertTrue(q1.ToString(), expected.Contains(td1.scoreDocs[i].doc));
            }

            AssertEquals(td1.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            if (scores)
            {
                AssertEquals(td1.scoreDocs[i].score, td2.scoreDocs[i].score, 10E-7);
            }
        }

        if (expected != null)
        {
            AssertEquals(q1.ToString(), expected.Count, searcher.Count(q1));
            AssertEquals(q2.ToString(), expected.Count, searcher.Count(q2));
        }
    }

    // Collecting without scores makes bulk scorers use DocIdSetIterator#intoBitSet
    private void AssertSameMatchesWithoutScores(IndexSearcher searcher, Query q1, Query q2, HashSet<int> expected)
    {
        HashSet<int> docs1 = CollectWithoutScores(searcher, q1);
        HashSet<int> docs2 = CollectWithoutScores(searcher, q2);
        AssertEquals(docs1, docs2);
        if (expected != null)
        {
            AssertEquals(q1.ToString(), expected, docs1);
            AssertEquals(q2.ToString(), expected, docs2);
        }
    }

    private static HashSet<int> MatchesFromArray(IndexReader reader, long[] values, int[] valueCounts, long min, long max, bool includeMin, bool includeMax)
    {
        HashSet<int> matches = new HashSet<int>();
        int maxValuesPerDoc = values.Length / valueCounts.Length;
        foreach (LeafReaderContext context in reader.Leaves())
        {
            // The id field only maps sorted/merged doc IDs back to the original input array.
            NumericDocValues ids = DocValues.GetNumeric(context.Reader(), "id");
            for (int doc = ids.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = ids.NextDoc())
            {
                if (context.Reader().GetLiveDocs() != null && context.Reader().GetLiveDocs().Get(doc) == false)
                {
                    continue;
                }

                int id = MathUtils.ToIntExact(ids.LongValue());
                for (int i = 0; i < valueCounts[id]; i++)
                {
                    long value = values[id * maxValuesPerDoc + i];
                    if ((value > min || (includeMin && value == min)) && (value < max || (includeMax && value == max)))
                    {
                        matches.Add(context.docBase + doc);
                        break;
                    }
                }
            }
        }

        return matches;
    }

    private static HashSet<int> CollectWithoutScores(IndexSearcher searcher, Query query)
    {
        return searcher.Search(query, new AnonymousCollectorManager());
    }

    private sealed class AnonymousCollectorManager() : CollectorManager<NoScoresCollector, HashSet<int>>
    {
        public NoScoresCollector NewCollector()
        {
            return new NoScoresCollector();
        }

        public HashSet<int> Reduce(ICollection<NoScoresCollector> collectors)
        {
            HashSet<int> docs = new HashSet<int>();
            collectors.ForEach(c => docs.AddAll(c.docs));
            return docs;
        }
    }

    private class NoScoresCollector : SimpleCollector
    {
        internal readonly HashSet<int> docs = new HashSet<int>();
        private int docBase;

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            docBase = context.docBase;
        }

        public override void Collect(int doc)
        {
            docs.Add(docBase + doc);
        }

        public override ScoreMode ScoreMode()
        {
            return Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    [Test]
    public virtual void TestEquals()
    {
        Query q1 = SortedNumericDocValuesField.NewSlowRangeQuery("foo", 3, 5);
        QueryUtils.CheckEqual(q1, SortedNumericDocValuesField.NewSlowRangeQuery("foo", 3, 5));
        QueryUtils.CheckUnequal(q1, SortedNumericDocValuesField.NewSlowRangeQuery("foo", 3, 6));
        QueryUtils.CheckUnequal(q1, SortedNumericDocValuesField.NewSlowRangeQuery("foo", 4, 5));
        QueryUtils.CheckUnequal(q1, SortedNumericDocValuesField.NewSlowRangeQuery("bar", 3, 5));
        Query q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("baz"), true, true);
        QueryUtils.CheckEqual(q2, SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("baz"), true, true));
        QueryUtils.CheckUnequal(q2, SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("baz"), NewBytesRef("baz"), true, true));
        QueryUtils.CheckUnequal(q2, SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("bar"), true, true));
        QueryUtils.CheckUnequal(q2, SortedSetDocValuesField.NewSlowRangeQuery("quux", NewBytesRef("bar"), NewBytesRef("baz"), true, true));
    }

    [Test]
    public virtual void TestToString()
    {
        Query q1 = SortedNumericDocValuesField.NewSlowRangeQuery("foo", 3, 5);
        AssertEquals("foo:[3 TO 5]", q1.ToString());
        AssertEquals("[3 TO 5]", q1.ToString("foo"));
        AssertEquals("foo:[3 TO 5]", q1.ToString("bar"));
        Query q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("baz"), true, true);
        AssertEquals("foo:[[62 61 72] TO [62 61 7a]]", q2.ToString());
        q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("baz"), false, true);
        AssertEquals("foo:{[62 61 72] TO [62 61 7a]]", q2.ToString());
        q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), NewBytesRef("baz"), false, false);
        AssertEquals("foo:{[62 61 72] TO [62 61 7a]}", q2.ToString());
        q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("bar"), null, true, true);
        AssertEquals("foo:[[62 61 72] TO *}", q2.ToString());
        q2 = SortedSetDocValuesField.NewSlowRangeQuery("foo", null, NewBytesRef("baz"), true, true);
        AssertEquals("foo:{* TO [62 61 7a]]", q2.ToString());
        AssertEquals("{* TO [62 61 7a]]", q2.ToString("foo"));
        AssertEquals("foo:{* TO [62 61 7a]]", q2.ToString("bar"));
    }

    [Test]
    public virtual void TestMissingField(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(random, dir);
        iw.AddDocument(new Lucene.Document.Document());
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        foreach (Query query in DummyArrays.AsList(NumericDocValuesField.NewSlowRangeQuery("foo", 2, 4), SortedNumericDocValuesField.NewSlowRangeQuery("foo", 2, 4), SortedDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("abc"), NewBytesRef("bcd"), random.NextBoolean(), random.NextBoolean()), SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("abc"), NewBytesRef("bcd"), random.NextBoolean(), random.NextBoolean())))
        {
            Weight w = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
            AssertNull(w.Scorer(searcher.GetIndexReader().Leaves()[0]));
        }

        reader.Dispose();
        dir.Dispose();
    }

    [Test]
    public virtual void TestSlowRangeQueryRewrite(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(random, dir);
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        QueryUtils.CheckEqual(NumericDocValuesField.NewSlowRangeQuery("foo", 10, 1).Rewrite(searcher), MatchNoDocsQuery.INSTANCE);
        QueryUtils.CheckEqual(NumericDocValuesField.NewSlowRangeQuery("foo", long.MinValue, long.MaxValue).Rewrite(searcher), new FieldExistsQuery("foo"));
        reader.Dispose();
        dir.Dispose();
    }

    [Test]
    public virtual void TestSortedNumericNPE(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(random, dir);
        double[] nums = new[]
        {
            -1.7147449030215377E-208,
            -1.6887024655302576E-11,
            1.534911516604164E113,
            0.0,
            2.6947996404505155E-166,
            -2.649722021970773E306,
            6.138239235731689E-198,
            2.3967090122610808E111
        };
        for (int i = 0; i < nums.Length; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new SortedNumericDocValuesField("dv", NumericUtils.DoubleToSortableLong(nums[i])));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        long lo = NumericUtils.DoubleToSortableLong(8.701032080293731E-226);
        long hi = NumericUtils.DoubleToSortableLong(2.0801416404385346E-41);
        Query query = SortedNumericDocValuesField.NewSlowRangeQuery("dv", lo, hi);
        // TODO: assert expected matches
        searcher.Search(query, searcher.reader.MaxDoc(), Sort.INDEXORDER);
        // swap order, should still work
        query = SortedNumericDocValuesField.NewSlowRangeQuery("dv", hi, lo);
        // TODO: assert expected matches
        searcher.Search(query, searcher.reader.MaxDoc(), Sort.INDEXORDER);
        reader.Dispose();
        dir.Dispose();
    }

    [Test]
    public virtual void TestSetEquals(Random random)
    {
        AssertEquals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L), NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L));
        AssertEquals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L, 32416190071L), NumericDocValuesField.NewSlowSetQuery("field", 17L, 32416190071L, 42L));
        AssertNotEquals(NumericDocValuesField.NewSlowSetQuery("field", 42L), NumericDocValuesField.NewSlowSetQuery("field2", 42L));
        AssertNotEquals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L), NumericDocValuesField.NewSlowSetQuery("field", 17L, 32416190071L));
    }

    [Test]
    public virtual void TestDuelSetVsTermsQuery(Random random)
    {
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            IList<long> allNumbers = new List<long>();
            int numNumbers = TestUtil.NextInt(random, 1, 1 << TestUtil.NextInt(random, 1, 10));
            for (int i = 0; i < numNumbers; ++i)
            {
                allNumbers.Add(random.NextLong());
            }

            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(random, dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                long number = allNumbers[random.NextInt(allNumbers.Count)];
                doc.Add(new StringField("text", number.ToString(), Field.Store.NO));
                doc.Add(new NumericDocValuesField("long", number));
                doc.Add(new SortedNumericDocValuesField("twolongs", number));
                doc.Add(new SortedNumericDocValuesField("twolongs", number * 2));
                iw.AddDocument(doc);
            }

            if (numNumbers > 1 && random.NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("text", allNumbers[0].ToString())));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            if (reader.NumDocs() == 0)
            {
                // may occasionally happen if all documents got the same term
                IOUtils.Dispose(reader, dir);
                continue;
            }

            for (int i = 0; i < 100; ++i)
            {
                float boost = random.NextFloat() * 10;
                int numQueryNumbers = TestUtil.NextInt(random, 1, 1 << TestUtil.NextInt(random, 1, 8));
                HashSet<long> queryNumbers = new HashSet<long>();
                HashSet<long> queryNumbersX2 = new HashSet<long>();
                for (int j = 0; j < numQueryNumbers; ++j)
                {
                    long number = allNumbers[random.NextInt(allNumbers.Count)];
                    queryNumbers.Add(number);
                    queryNumbersX2.Add(2 * number);
                }

                long[] queryNumbersArray = queryNumbers.Stream().MapToLong(v=>v).ToArray();
                long[] queryNumbersX2Array = queryNumbersX2.Stream().MapToLong(v=>v).ToArray();
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                foreach (long number in queryNumbers)
                {
                    bq.Add(new TermQuery(new Term("text", number.ToString())), BooleanClause.Occur.SHOULD);
                }

                Query q1 = new BoostQuery(new ConstantScoreQuery(bq.Build()), boost);
                Query q2 = new BoostQuery(NumericDocValuesField.NewSlowSetQuery("long", queryNumbersArray), boost);
                AssertSameMatches(searcher, q1, q2, true);
                Query q3 = new BoostQuery(SortedNumericDocValuesField.NewSlowSetQuery("twolongs", queryNumbersArray), boost);
                AssertSameMatches(searcher, q1, q3, true);
                Query q4 = new BoostQuery(SortedNumericDocValuesField.NewSlowSetQuery("twolongs", queryNumbersX2Array), boost);
                AssertSameMatches(searcher, q1, q4, true);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    [Test]
    public virtual void TestSortedNumericDocValuesRangeQueryCount(Random random)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(random, dir))
        {
            for (int i = 0; i < 100; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(SortedNumericDocValuesField.IndexedField("with_index", 100 + i));
                doc.Add(new SortedNumericDocValuesField("without_index", 100 + i));
                if (i != 55)
                {
                    doc.Add(SortedNumericDocValuesField.IndexedField("sparse", 100 + i));
                }

                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.ForceMerge(1);
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 0, 50), 0);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("without_index", 0, 50), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 0, 50), 0);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 50, 250), 100);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("without_index", 50, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 50, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 150, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("without_index", 150, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 150, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 250, 350), 0);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("without_index", 250, 350), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 250, 350), 0);
            }

            iw.DeleteDocuments(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 102, 103));
            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 0, 50), 0);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 50, 250), 98);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 150, 250), -1);
                AssertCount(searcher, SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 250, 350), 0);
            }
        }
    }

    private void AssertCount(IndexSearcher searcher, Query query, int expectedCount)
    {
        Weight w = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1.0F);
        AssertEquals(expectedCount, w.Count(searcher.reader.Leaves().GetFirst()));
    }

    [Test]
    public virtual void TestSortedSetDocValuesRangeQueryCount()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < 100; i++)
            {
                string val = String.Format(Locale.ROOT, "{0:D3}", i);
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(SortedSetDocValuesField.IndexedField("with_index", NewBytesRef(val)));
                doc.Add(new SortedSetDocValuesField("without_index", NewBytesRef(val)));
                if (i != 55)
                {
                    doc.Add(SortedSetDocValuesField.IndexedField("sparse", NewBytesRef(val)));
                }

                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.ForceMerge(1);
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                // Nonexistent field
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("nonexistent", NewBytesRef("000"), NewBytesRef("099"), true, true), 0);
                // Below all values: range is entirely before "000"
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("!"), NewBytesRef("/"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("!"), NewBytesRef("/"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("!"), NewBytesRef("/"), true, true), 0);
                // Match all values: "000" through "099"
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("000"), NewBytesRef("099"), true, true), 100);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("000"), NewBytesRef("099"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("000"), NewBytesRef("099"), true, true), -1);
                // Partial match: "050" through "060" = 11 values
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("050"), NewBytesRef("060"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("050"), NewBytesRef("060"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("050"), NewBytesRef("060"), true, true), -1);
                // Partial match with bounds not in the index: "0501" falls between "050" and "051"
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("0501"), NewBytesRef("100"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("0501"), NewBytesRef("100"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("0501"), NewBytesRef("100"), true, true), -1);
                // Non-indexed bounds that cover all values: "//" < "000" and "1000" > "099"
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("//"), NewBytesRef("1000"), true, true), 100);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("//"), NewBytesRef("1000"), true, true), -1);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("//"), NewBytesRef("1000"), true, true), -1);
                // Non-indexed bounds that match nothing: "0991" through "0999" are above all values
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("0991"), NewBytesRef("0999"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("0991"), NewBytesRef("0999"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("0991"), NewBytesRef("0999"), true, true), 0);
                // Above all values: range is entirely after "099"
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("100"), NewBytesRef("199"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("without_index", NewBytesRef("100"), NewBytesRef("199"), true, true), 0);
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("sparse", NewBytesRef("100"), NewBytesRef("199"), true, true), 0);
            }

            // Delete docs with values "020" through "030" (11 docs)
            iw.DeleteDocuments(SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("020"), NewBytesRef("030"), true, true));
            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                // Below all values still matches nothing
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("!"), NewBytesRef("/"), true, true), 0);
                // All values minus 11 deleted = 89
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("000"), NewBytesRef("099"), true, true), 89);
                // Partial match still can't be counted cheaply
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("050"), NewBytesRef("060"), true, true), -1);
                // Above all values still matches nothing
                AssertCount(searcher, SortedSetDocValuesField.NewSlowRangeQuery("with_index", NewBytesRef("100"), NewBytesRef("199"), true, true), 0);
            }
        }
    }

    [Test]
    public virtual void TestSortedNumericDocValuesRangeQueryRewrites(Random random)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(random, dir))
        {
            for (int i = 0; i < 100; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(SortedNumericDocValuesField.IndexedField("with_index", 100 + i));
                doc.Add(new SortedNumericDocValuesField("without_index", 100 + i));
                if (i % 17 == 0)
                {
                    iw.Commit();
                }

                if (i != 55)
                {
                    doc.Add(SortedNumericDocValuesField.IndexedField("sparse", 100 + i));
                }

                if (i == 74)
                {
                    doc.Add(SortedNumericDocValuesField.IndexedField("super_sparse", 174));
                }

                iw.AddDocument(doc);
            }

            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 0, 50)), InstanceOf(typeof(MatchNoDocsQuery)));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 0, 250)), InstanceOf(typeof(MatchAllDocsQuery)));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 0, 50)), InstanceOf(typeof(MatchNoDocsQuery)));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("super_sparse", 0, 50)), InstanceOf(typeof(MatchNoDocsQuery)));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("super_sparse", 250, 350)), InstanceOf(typeof(MatchNoDocsQuery)));
                // A range that covers the field's only value but not every doc rewrites to a
                // FieldExistsQuery (super_sparse has a value on a single doc).
                AssertEquals(new FieldExistsQuery("super_sparse"), searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("super_sparse", 174, 174)));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 0, 150)).GetType().ToString(), ContainsString("SortedNumericDocValuesRangeQuery"));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 150, 250)).GetType().ToString(), ContainsString("SortedNumericDocValuesRangeQuery"));
                AssertThat(searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("with_index", 120, 150)).GetType().ToString(), ContainsString("SortedNumericDocValuesRangeQuery"));
                // A range that covers every value of a sparse field (a value on all but one doc) rewrites
                // to a FieldExistsQuery rather than staying a range query.
                AssertEquals(new FieldExistsQuery("sparse"), searcher.Rewrite(SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 0, 250)));
            }
        }
    }

    [Test]
    public virtual void TestDocValueQueryWhenFieldNameIsAlsoUsedForPoints(Random random)
    {
        // GITHUB#16573: a field name used for both DoublePoint and (sorted-)numeric doc values must not
        // let a point-stats-based range rewrite drop matching docs. Each exact-value query must find
        // its
        // one document, whether the doc-values were written as raw double bits (as Solr does) or via
        // DoubleDocValuesField (as Lucene does), and whether or not the query is wrapped in an
        // IndexOrDocValuesQuery.
        string solrField = "solr_p_d_dv";
        string luceneField = "lucene_p_d_dv";
        IList<double> values = ListUtils.Of(double.Epsilon, double.MaxValue, double.NegativeInfinity, double.PositiveInfinity, -1D * double.Epsilon, -1D * double.MaxValue);
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(random, dir))
        {
            foreach (double val in values)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new DoublePoint(solrField, val));
                doc.Add(new NumericDocValuesField(solrField, DoubleUtils.DoubleToInt64Bits(val)));
                iw.AddDocument(doc);

                doc = new Lucene.Document.Document();
                doc.Add(new DoublePoint(luceneField, val));
                doc.Add(new DoubleDocValuesField(luceneField, val));
                iw.AddDocument(doc);
            }

            iw.Commit();
            iw.ForceMerge(1);
            using (IndexReader reader = iw.GetReader())
            {
                AssertEquals(1, reader.Leaves().Count);
                IndexSearcher searcher = NewSearcher(reader, false);
                IList<string> errors = new List<string>();
                foreach (double val in values)
                {
                    long solrBits = DoubleUtils.DoubleToInt64Bits(val);
                    long luceneBits = DoubleUtils.DoubleToRawInt64Bits(val);
                    foreach (Query q in ListUtils.Of(SortedNumericDocValuesField.NewSlowRangeQuery(luceneField, luceneBits, luceneBits), SortedNumericDocValuesField.NewSlowRangeQuery(solrField, solrBits, solrBits), /* wrapping in IndexOrDocValuesQuery must not change the result */ new IndexOrDocValuesQuery(DoublePoint.NewRangeQuery(luceneField, val, val), SortedNumericDocValuesField.NewSlowRangeQuery(luceneField, luceneBits, luceneBits)), new IndexOrDocValuesQuery(DoublePoint.NewRangeQuery(solrField, val, val), SortedNumericDocValuesField.NewSlowRangeQuery(solrField, solrBits, solrBits))))
                    {
                        TotalHits h = searcher.Search(q, 99999).totalHits;
                        if (1 != h.value)
                        {
                            errors.Add(q + " => " + h);
                        }
                    }
                }

                AssertEquals(ListUtils.Of<string>(), errors);
            }
        }
    }

    [Test]
    public virtual void TestPrimarySortDenseSortedDocValuesExactMatch(Random random)
    {
        DoTestPrimarySortDenseExactMatch(random, SortField.Type.STRING, ((i) => SortedDocValuesField.IndexedField("dv", NewBytesRef(i + ""))), ((i) => SortedDocValuesField.NewSlowRangeQuery("dv", NewBytesRef(i + ""), NewBytesRef(i + ""), true, true)));
    }

    [Test]
    public virtual void TestPrimarySortDenseNumericDocValuesExactMatch(Random random)
    {
        DoTestPrimarySortDenseExactMatch(random, SortField.Type.LONG, ((i) => NumericDocValuesField.IndexedField("dv", i)), ((i) => NumericDocValuesField.NewSlowRangeQuery("dv", i, i)));
    }

    public virtual void DoTestPrimarySortDenseExactMatch(Random random, SortField.Type type, IntFunction<IndexableField> fields, IntFunction<Query> queries)
    {
        bool deletes = random.NextBoolean();
        Lucene.Store.Directory dir = NewDirectory();
        int skipIntervalSize = random.NextInt(4, 4096);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(skipIntervalSize));
        config.SetIndexSort(new Sort(new SortField("dv", type, random.NextBoolean())));
        int numBlocks = random.NextInt(4, 16);
        int[] sizes = new int[numBlocks];
        for (int i = 0; i < numBlocks; i++)
        {
            sizes[i] = random.NextInt(1, 250);
        }

        int[] totalSizes = new int[numBlocks];
        RandomIndexWriter iw = new RandomIndexWriter(random, dir, config);
        for (int i = 0; i < numBlocks; i++)
        {
            totalSizes[i] = sizes[i];
            for (int j = 0; j < sizes[i]; j++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                IndexableField dv = fields(i);
                doc.Add(dv);
                iw.AddDocument(doc);
                if (deletes && random.NextInt(10) == 0)
                {
                    doc = new Lucene.Document.Document();
                    doc.Add(dv);
                    doc.Add(new StringField("id", "to_delete", Field.Store.NO));
                    iw.AddDocument(doc);
                    totalSizes[i]++;
                }
            }
        }

        iw.Commit();
        iw.ForceMerge(1);
        if (deletes)
        {
            iw.DeleteDocuments(new TermQuery(new Term("id", "to_delete")));
        }

        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);
        iw.Dispose();
        for (int i = 0; i < numBlocks; i++)
        {
            Query q = queries(i);
            AssertEquals(sizes[i], searcher.Count(q));
            AssertEquals(sizes[i], searcher.Search(q, 1000).totalHits.value);
            // check cost
            AssertEquals(1, reader.Leaves().Count);
            LeafReaderContext ctx = reader.Leaves()[0];
            Query rewritten = searcher.Rewrite(q);
            Weight weight = rewritten.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
            ScorerSupplier supplier = weight.ScorerSupplier(ctx);
            AssertThat(supplier.Cost(), GreaterThanOrEqualTo((long)(sizes[i])));
            AssertThat(supplier.Cost(), LessThanOrEqualTo(totalSizes[i] + 2L * skipIntervalSize));
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedNumericDocValuesRangeQuery can use a secondary sort field to accelerate
    /// querying if the primary sort field is single-valued and therefore a no-op
    /// </summary>
    public virtual void TestSortedNumericRangeQueryOptimizesWithConstantPrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.LONG), /* constant → no-op */ new SortField("secondary", SortField.Type.LONG))); // varying → effective primary
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("primary", 42)); // constant, skip index present
            doc.Add(NumericDocValuesField.IndexedField("secondary", i)); // varying
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary has a constant value, so getPrimarySortField skips it and returns "secondary".
        // The query on "secondary" should therefore use SortedSkipperScorerSupplier,
        // which yields a plain range iterator with no two-phase iterator.
        Query query = SortedNumericDocValuesField.NewSlowRangeQuery("secondary", 3, 7);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNull("SortedSkipperScorerSupplier should be used when primary sort is a no-op", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedNumericDocValuesRangeQuery can use a secondary sort field to accelerate
    /// querying if the primary sort field is empty and therefore a no-op
    /// </summary>
    public virtual void TestSortedNumericRangeQueryOptimizesWithEmptyPrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.LONG), /* empty → no-op */ new SortField("secondary", SortField.Type.LONG))); // varying → effective primary
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // nothing added for the primary sort field
            doc.Add(NumericDocValuesField.IndexedField("secondary", i)); // varying
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary has a constant value, so getPrimarySortField skips it and returns "secondary".
        // The query on "secondary" should therefore use SortedSkipperScorerSupplier,
        // which yields a plain range iterator with no two-phase iterator.
        Query query = SortedNumericDocValuesField.NewSlowRangeQuery("secondary", 3, 7);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNull("SortedSkipperScorerSupplier should be used when primary sort is a no-op", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedNumericDocValuesRangeQuery does not use a secondary sort field to
    /// accelerate querying if the primary sort field is a genuine sort field.
    /// </summary>
    public virtual void TestSortedNumericRangeQueryDoesNotOptimizeWithActivePrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.LONG), /* multiple values → effective primary */ new SortField("secondary", SortField.Type.LONG)));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("primary", i)); // varying
            doc.Add(NumericDocValuesField.IndexedField("secondary", i)); // varying
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary is active, so getPrimarySortField returns "primary", not "secondary".
        // The query on "secondary" must fall back to the TwoPhaseIterator path.
        Query query = SortedNumericDocValuesField.NewSlowRangeQuery("secondary", 3, 7);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNotNull("TwoPhaseIterator fallback should be used when secondary is not the effective primary", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedSetDocValuesRangeQuery can use a secondary sort field to accelerate
    /// querying if the primary sort field is single-valued and therefore a no-op
    /// </summary>
    public virtual void TestSortedSetRangeQueryOptimizesWithConstantPrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.STRING), /* constant → no-op */ new SortField("secondary", SortField.Type.STRING))); // varying → effective primary
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(SortedDocValuesField.IndexedField("primary", NewBytesRef("constant")));
            doc.Add(SortedDocValuesField.IndexedField("secondary", NewBytesRef(String.Format(Locale.ROOT, "{0:D3}", i))));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary has a constant ordinal, so getPrimarySortField skips it and returns "secondary".
        // The query on "secondary" should therefore use SortedSkipperScorerSupplier,
        // which yields a plain range iterator with no two-phase iterator.
        Query query = SortedSetDocValuesField.NewSlowRangeQuery("secondary", NewBytesRef("003"), NewBytesRef("007"), true, true);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNull("SortedSkipperScorerSupplier should be used when primary sort is a no-op", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedSetDocValuesRangeQuery can use a secondary sort field to accelerate
    /// querying if the primary sort field is empty and therefore a no-op
    /// </summary>
    public virtual void TestSortedSetRangeQueryOptimizesWithEmptyPrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.STRING), /* constant → no-op */ new SortField("secondary", SortField.Type.STRING))); // varying → effective primary
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // no values added for primary field
            doc.Add(SortedDocValuesField.IndexedField("secondary", NewBytesRef(String.Format(Locale.ROOT, "{0:D3}", i))));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary has a constant ordinal, so getPrimarySortField skips it and returns "secondary".
        // The query on "secondary" should therefore use SortedSkipperScorerSupplier,
        // which yields a plain range iterator with no two-phase iterator.
        Query query = SortedSetDocValuesField.NewSlowRangeQuery("secondary", NewBytesRef("003"), NewBytesRef("007"), true, true);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNull("SortedSkipperScorerSupplier should be used when primary sort is a no-op", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that SortedSetDocValuesRangeQuery does not use a secondary sort field to accelerate
    /// querying if the primary sort field is a genuine sort field.
    /// </summary>
    public virtual void TestSortedSetRangeQueryDoesNotOptimizeWithActivePrimary(Random random)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetIndexSort(new Sort(new SortField("primary", SortField.Type.STRING), /* multiple values → effective primary */ new SortField("secondary", SortField.Type.STRING)));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 10; i++)
        {
            string val = String.Format(Locale.ROOT, "{0:D3}", i);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(SortedDocValuesField.IndexedField("primary", NewBytesRef(val))); // varying
            doc.Add(SortedDocValuesField.IndexedField("secondary", NewBytesRef(val))); // varying
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);

        // primary is active, so getPrimarySortField returns "primary", not "secondary".
        // The query on "secondary" must fall back to the TwoPhaseIterator path.
        Query query = SortedSetDocValuesField.NewSlowRangeQuery("secondary", NewBytesRef("003"), NewBytesRef("007"), true, true);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertNotNull(scorer);
        AssertNotNull("TwoPhaseIterator fallback should be used when secondary is not the effective primary", scorer.TwoPhaseIterator());

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// With a parent field only the blocks are sorted, by the sort key of their parent, so the value
    /// of a child says nothing about its position. The primary-sort shortcut, which derives a
    /// contiguous doc-ID range from the skipper, must not be used then, even if every document has a
    /// value.
    /// </summary>
    public virtual void TestRangeQueryDenseSkipperPrimarySortWithBlocksSortedNumeric(Random random)
    {
        foreach (bool reverse in new bool[] { false, true })
        {
            DoTestRangeQueryWithBlocks(random, new SortedNumericSortField("field", SortField.Type.LONG, reverse), v => SortedNumericDocValuesField.IndexedField("field", v), (lo, hi) => SortedNumericDocValuesField.NewSlowRangeQuery("field", lo, hi));
        }
    }

    public virtual void TestRangeQueryDenseSkipperPrimarySortWithBlocksNumeric(Random random)
    {
        foreach (bool reverse in new bool[] { false, true })
        {
            DoTestRangeQueryWithBlocks(random, new SortField("field", SortField.Type.LONG, reverse), v => NumericDocValuesField.IndexedField("field", v), (lo, hi) => NumericDocValuesField.NewSlowRangeQuery("field", lo, hi));
        }
    }

    public virtual void TestRangeQueryDenseSkipperPrimarySortWithBlocksSortedSet(Random random)
    {
        foreach (bool reverse in new bool[] { false, true })
        {
            DoTestRangeQueryWithBlocks(random, new SortedSetSortField("field", reverse), v => SortedSetDocValuesField.IndexedField("field", new BytesRef(new byte[] { (byte)v })), (lo, hi) => SortedSetDocValuesField.NewSlowRangeQuery("field", new BytesRef(new byte[] { (byte)lo }), new BytesRef(new byte[] { (byte)hi }), true, true));
        }
    }

    public virtual void TestRangeQueryDenseSkipperPrimarySortWithBlocksSorted(Random random)
    {
        foreach (bool reverse in new bool[] { false, true })
        {
            DoTestRangeQueryWithBlocks(random, new SortField("field", SortField.Type.STRING, reverse), v => SortedDocValuesField.IndexedField("field", new BytesRef(new byte[] { (byte)v })), (lo, hi) => SortedDocValuesField.NewSlowRangeQuery("field", new BytesRef(new byte[] { (byte)lo }), new BytesRef(new byte[] { (byte)hi }), true, true));
        }
    }

    private delegate Query RangeQueryFactory(long lower, long upper);

    /// <summary>
    /// Indexes the blocks [child 2, parent 1] and [child 0, parent 0], sorted by the value of the
    /// parent, so the values by doc ID are [0, 0, 2, 1] when ascending (and [2, 1, 0, 0] descending).
    /// All documents have a value and the field has a skipper.
    /// </summary>
    private void DoTestRangeQueryWithBlocks(Random random, SortField sortField, Func<long, IndexableField> fieldFactory, RangeQueryFactory queryFactory)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(GetCodec(random));
        config.SetParentField("parent");
        config.SetIndexSort(new Sort(sortField));
        RandomIndexWriter iw = new RandomIndexWriter(random, dir, config);

        // id -> value
        long[][] blocks = new long[][] { new long[] { 0, 2, 1, 1 }, new long[] { 2, 0, 3, 0 } };
        foreach (long[] b in blocks)
        {
            Lucene.Document.Document child = new Lucene.Document.Document();
            child.Add(new StoredField("id", (int)b[0]));
            child.Add(fieldFactory(b[1]));
            Lucene.Document.Document parent = new Lucene.Document.Document();
            parent.Add(new StoredField("id", (int)b[2]));
            parent.Add(fieldFactory(b[3]));
            iw.AddDocuments(ListUtils.Of(child, parent));
        }

        iw.ForceMerge(1);
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);
        iw.Dispose();

        long[] values = new long[] { 2, 1, 0, 0 };
        for (long lo = 0; lo <= 2; ++lo)
        {
            for (long hi = lo; hi <= 2; ++hi)
            {
                HashSet<int> expected = new HashSet<int>();
                for (int id = 0; id < values.Length; ++id)
                {
                    if (values[id] >= lo && values[id] <= hi)
                    {
                        expected.Add(id);
                    }
                }

                Query query = queryFactory(lo, hi);
                HashSet<int> actual = new HashSet<int>();
                foreach (ScoreDoc sd in searcher.Search(query, 10).scoreDocs)
                {
                    actual.Add(searcher.StoredFields().Document(sd.doc).GetField("id").NumericValue().IntValue());
                }

                string message = "[" + lo + "," + hi + "]";
                AssertEquals(message, expected, actual);
                AssertEquals(message, expected.Count, searcher.Count(query));
            }
        }

        reader.Dispose();
        dir.Dispose();
    }
}