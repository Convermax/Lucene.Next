using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.RandomLongValues;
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
[LuceneTestCase.SuppressCodecs(value: "SimpleText")]
public class TestIndexSortSortedNumericDocValuesRangeQuery : LuceneTestCase
{
    public virtual void TestSameHitsAsPointRangeQuery()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            bool reverse = Random().NextBoolean();
            bool enableMissingValue = Random().NextBoolean();
            long? missingValue = null;
            if (enableMissingValue)
            {
                missingValue = Random().NextBoolean() ? TestUtil.NextLong(Random(), -100, 10000) : (Random().NextBoolean() ? long.MinValue : long.MaxValue);
            }

            SortField sortField = new SortedNumericSortField("dv", SortField.Type.LONG, reverse, SortedNumericSelector.Type.MIN, missingValue);
            iwc.SetIndexSort(new Sort(sortField));
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
            int numDocs = AtLeast(100);
            RandomLongValues randomValues = RandomLongValues.Random(Random());
            long[] inputValues = new long[numDocs];
            bool[] hasValue = new bool[numDocs];
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("id", i));
                int numValues = TestUtil.NextInt(Random(), 0, 1);
                for (int j = 0; j < numValues; ++j)
                {
                    long value = inputValues[i] = randomValues.NextValue();
                    hasValue[i] = true;
                    doc.Add(new SortedNumericDocValuesField("dv", value));
                    doc.Add(new LongPoint("idx", value));
                }

                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(LongPoint.NewRangeQuery("idx", 0L, 10L));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                Bounds bounds = randomValues.NextBound();
                long min = bounds.Min();
                long max = bounds.Max();
                Query q1 = LongPoint.NewRangeQuery("idx", min, max);
                Query q2 = CreateQuery("dv", min, max);
                AssertSameHits(searcher, q1, q2, false);
                AssertMatchesFromArray(searcher, q2, inputValues, hasValue, min, max);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestSameHitsAsPointRangeQueryIntSort()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            bool reverse = Random().NextBoolean();
            bool enableMissingValue = Random().NextBoolean();
            int? missingValue = null;
            if (enableMissingValue)
            {
                missingValue = Random().NextBoolean() ? TestUtil.NextInt(Random(), -100, 10000) : (Random().NextBoolean() ? int.MinValue : int.MaxValue);
            }

            SortField sortField = new SortedNumericSortField("dv", SortField.Type.INT, reverse, SortedNumericSelector.Type.MIN, missingValue);
            iwc.SetIndexSort(new Sort(sortField));
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
            int numDocs = AtLeast(100);
            long[] inputValues = new long[numDocs];
            bool[] hasValue = new bool[numDocs];
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("id", i));
                int numValues = TestUtil.NextInt(Random(), 0, 1);
                for (int j = 0; j < numValues; ++j)
                {
                    int value = TestUtil.NextInt(Random(), -100, 10000);
                    inputValues[i] = value;
                    hasValue[i] = true;
                    doc.Add(new SortedNumericDocValuesField("dv", value));
                    doc.Add(new IntPoint("idx", value));
                }

                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(IntPoint.NewRangeQuery("idx", 0, 10));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                int min = Random().NextBoolean() ? int.MinValue : TestUtil.NextInt(Random(), -100, 10000);
                int max = Random().NextBoolean() ? int.MaxValue : TestUtil.NextInt(Random(), -100, 10000);
                Query q1 = IntPoint.NewRangeQuery("idx", min, max);
                Query q2 = CreateQuery("dv", min, max);
                AssertSameHits(searcher, q1, q2, false);
                AssertMatchesFromArray(searcher, q2, inputValues, hasValue, min, max);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private static void AssertMatchesFromArray(IndexSearcher searcher, Query query, long[] values, bool[] hasValue, long min, long max)
    {
        HashSet<int> expected = new HashSet<int>();
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            NumericDocValues ids = DocValues.GetNumeric(context.Reader(), "id");
            for (int doc = ids.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = ids.NextDoc())
            {
                if (context.Reader().GetLiveDocs() != null && context.Reader().GetLiveDocs().Get(doc) == false)
                {
                    continue;
                }

                int id = MathUtils.ToIntExact(ids.LongValue());
                if (hasValue[id] && values[id] >= min && values[id] <= max)
                {
                    expected.Add(context.docBase + doc);
                }
            }
        }

        HashSet<int> actual = new HashSet<int>();
        foreach (ScoreDoc scoreDoc in searcher.Search(query, Math.Max(1, searcher.GetIndexReader().MaxDoc())).scoreDocs)
        {
            actual.Add(scoreDoc.doc);
        }

        AssertEquals(query.ToString(), expected, actual);
        AssertEquals(query.ToString(), expected.Count, searcher.Count(query));
    }

    private static void AssertSameHits(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        int maxDoc = searcher.GetIndexReader().MaxDoc();
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        AssertEquals(td1.totalHits.value, td2.totalHits.value);
        for (int i = 0; i < td1.scoreDocs.Length; ++i)
        {
            AssertEquals(td1.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            if (scores)
            {
                AssertEquals(td1.scoreDocs[i].score, td2.scoreDocs[i].score, 10E-7);
            }
        }
    }

    public virtual void TestEquals()
    {
        Query q1 = CreateQuery("foo", 3, 5);
        QueryUtils.CheckEqual(q1, CreateQuery("foo", 3, 5));
        QueryUtils.CheckUnequal(q1, CreateQuery("foo", 3, 6));
        QueryUtils.CheckUnequal(q1, CreateQuery("foo", 4, 5));
        QueryUtils.CheckUnequal(q1, CreateQuery("bar", 3, 5));
    }

    public virtual void TestToString()
    {
        Query q1 = CreateQuery("foo", 3, 5);
        AssertEquals("foo:[3 TO 5]", q1.ToString());
        AssertEquals("[3 TO 5]", q1.ToString("foo"));
        AssertEquals("foo:[3 TO 5]", q1.ToString("bar"));
    }

    public virtual void TestIndexSortDocValuesWithEvenLength()
    {
        foreach (SortField.Type type in new SortField.Type[]
        {
            SortField.Type.INT,
            SortField.Type.LONG
        }

        )
        {
            TestIndexSortDocValuesWithEvenLength(true, type);
            TestIndexSortDocValuesWithEvenLength(false, type);
        }
    }

    public virtual void TestIndexSortDocValuesWithEvenLength(bool reverse, SortField.Type type)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("field", type, reverse));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateDocument("field", -80));
        writer.AddDocument(CreateDocument("field", -5));
        writer.AddDocument(CreateDocument("field", 0));
        writer.AddDocument(CreateDocument("field", 0));
        writer.AddDocument(CreateDocument("field", 30));
        writer.AddDocument(CreateDocument("field", 35));
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // Test ranges consisting of one value.
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -80), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -5, -5), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 0), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 30, 30), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 35, 35), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -90, -90), 0);
        AssertNumberOfHits(searcher, CreateQuery("field", 5, 5), 0);
        AssertNumberOfHits(searcher, CreateQuery("field", 40, 40), 0);
        // Test the lower end of the document value range.
        AssertNumberOfHits(searcher, CreateQuery("field", -90, -4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -70, -4), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -5), 2);
        // Test the upper end of the document value range.
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 34), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 35), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 36), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 30, 35), 2);
        // Test multiple occurrences of the same value.
        AssertNumberOfHits(searcher, CreateQuery("field", -4, 4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -4, 0), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 30), 3);
        // Test ranges that span all documents.
        AssertNumberOfHits(searcher, CreateQuery("field", -80, 35), 6);
        AssertNumberOfHits(searcher, CreateQuery("field", -90, 40), 6);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private static void AssertNumberOfHits(IndexSearcher searcher, Query query, int numberOfHits)
    {
        AssertEquals(numberOfHits, searcher.Search(query, DummyTotalHitCountCollector.CreateManager()));
        AssertEquals(numberOfHits, searcher.Count(query));
    }

    public virtual void TestIndexSortDocValuesWithOddLength()
    {
        TestIndexSortDocValuesWithOddLength(false);
        TestIndexSortDocValuesWithOddLength(true);
    }

    public virtual void TestIndexSortDocValuesWithOddLength(bool reverse)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("field", SortField.Type.LONG, reverse));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateDocument("field", -80));
        writer.AddDocument(CreateDocument("field", -5));
        writer.AddDocument(CreateDocument("field", 0));
        writer.AddDocument(CreateDocument("field", 0));
        writer.AddDocument(CreateDocument("field", 5));
        writer.AddDocument(CreateDocument("field", 30));
        writer.AddDocument(CreateDocument("field", 35));
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // Test ranges consisting of one value.
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -80), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -5, -5), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 0), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 5, 5), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 30, 30), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 35, 35), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -90, -90), 0);
        AssertNumberOfHits(searcher, CreateQuery("field", 6, 6), 0);
        AssertNumberOfHits(searcher, CreateQuery("field", 40, 40), 0);
        // Test the lower end of the document value range.
        AssertNumberOfHits(searcher, CreateQuery("field", -90, -4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -70, -4), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", -80, -5), 2);
        // Test the upper end of the document value range.
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 34), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 35), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 25, 36), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 30, 35), 2);
        // Test multiple occurrences of the same value.
        AssertNumberOfHits(searcher, CreateQuery("field", -4, 4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -4, 0), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 4), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", 0, 30), 4);
        // Test ranges that span all documents.
        AssertNumberOfHits(searcher, CreateQuery("field", -80, 35), 7);
        AssertNumberOfHits(searcher, CreateQuery("field", -90, 40), 7);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexSortDocValuesWithSingleValue()
    {
        TestIndexSortDocValuesWithSingleValue(false);
        TestIndexSortDocValuesWithSingleValue(true);
    }

    private void TestIndexSortDocValuesWithSingleValue(bool reverse)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("field", SortField.Type.LONG, reverse));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateDocument("field", 42));
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertNumberOfHits(searcher, CreateQuery("field", 42, 43), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 42, 42), 1);
        AssertNumberOfHits(searcher, CreateQuery("field", 41, 41), 0);
        AssertNumberOfHits(searcher, CreateQuery("field", 43, 43), 0);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexSortMissingValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        SortField sortField = new SortedNumericSortField("field", SortField.Type.LONG, false, SortedNumericSelector.Type.MIN, Random().NextLong());
        iwc.SetIndexSort(new Sort(sortField));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateDocument("field", -80));
        writer.AddDocument(CreateDocument("field", -5));
        writer.AddDocument(CreateDocument("field", 0));
        writer.AddDocument(CreateDocument("field", 35));
        writer.AddDocument(CreateDocument("other-field", 0));
        writer.AddDocument(CreateDocument("other-field", 10));
        writer.AddDocument(CreateDocument("other-field", 20));
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertNumberOfHits(searcher, CreateQuery("field", -70, 0), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -2, 35), 2);
        AssertNumberOfHits(searcher, CreateQuery("field", -80, 35), 4);
        AssertNumberOfHits(searcher, CreateQuery("field", long.MinValue, long.MaxValue), 4);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoDocuments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Lucene.Document.Document());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = CreateQuery("foo", 2, 4);
        Weight w = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
        AssertNull(w.Scorer(searcher.GetIndexReader().Leaves()[0]));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewriteExhaustiveRange()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Lucene.Document.Document());
        IndexReader reader = writer.GetReader();
        Query query = CreateQuery("field", long.MinValue, long.MaxValue);
        Query rewrittenQuery = query.Rewrite(NewSearcher(reader));
        AssertEquals(new FieldExistsQuery("field"), rewrittenQuery);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewriteFallbackToMatchNone()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Lucene.Document.Document());
        IndexReader reader = writer.GetReader();
        // An empty BooleanQuery rewrites to a MatchNoDocsQuery; the wrapper matches the same docs as
        // its
        // fallback, so it collapses to that MatchNoDocsQuery instead of re-wrapping it.
        Query fallbackQuery = new BooleanQuery.Builder().Build();
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field", 1, 42, fallbackQuery);
        AssertEquals(MatchNoDocsQuery.INSTANCE, query.Rewrite(NewSearcher(reader)));

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public void TestRewriteFallbackReWrapped()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(new Lucene.Document.Document());
        IndexReader reader = writer.GetReader();

        // A fallback that rewrites to a non-terminal query (BoostQuery with boost 1 unwraps to its
        // inner query) keeps the index-sort wrapper, now wrapping the rewritten fallback.
        TermQuery inner = new TermQuery(new Term("field", "x"));
        Query fallbackQuery = new BoostQuery(inner, 1.0F);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field", 1, 42, fallbackQuery);

        Query rewrittenQuery = query.Rewrite(NewSearcher(reader));
        MatcherAssert.AssertThat(rewrittenQuery, InstanceOf(typeof(IndexSortSortedNumericDocValuesRangeQuery)));
        AssertEquals(inner, ((IndexSortSortedNumericDocValuesRangeQuery)rewrittenQuery).GetFallbackQuery());
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public void TestRewriteFallbackToFieldExists()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // Indexed (skip-indexed) sorted-numeric field on all docs but one, so the field is sparse and
        // its values span [100, 108].
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i != 5)
            {
                doc.Add(SortedNumericDocValuesField.IndexedField("field", 100 + i));
            }

            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();

        // A range covering every value of the sparse field: the fallback rewrites to a
        // FieldExistsQuery,
        // which the index-sort query must return directly rather than re-wrapping.
        Query fallbackQuery = SortedNumericDocValuesField.NewSlowRangeQuery("field", 0, 250);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field", 0, 250, fallbackQuery);
        AssertEquals(new FieldExistsQuery("field"), query.Rewrite(NewSearcher(reader)));
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that the index sort optimization not activated if there is no index sort.
    /// </summary>
    public virtual void TestNoIndexSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        writer.AddDocument(CreateDocument("field", 0));
        TestIndexSortOptimizationDeactivated(writer);
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that the index sort optimization is not activated when the sort is on the wrong field.
    /// </summary>
    public virtual void TestIndexSortOnWrongField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("other-field", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateDocument("field", 0));
        TestIndexSortOptimizationDeactivated(writer);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestOtherSortTypes()
    {
        foreach (SortField.Type type in new SortField.Type[]
        {
            SortField.Type.FLOAT,
            SortField.Type.DOUBLE
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            Sort indexSort = new Sort(new SortedNumericSortField("field", type));
            iwc.SetIndexSort(indexSort);
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
            writer.AddDocument(CreateDocument("field", 0));
            TestIndexSortOptimizationDeactivated(writer);
            writer.Dispose();
            dir.Dispose();
        }
    }

    /// <summary>
    /// Test that the index sort optimization is not activated when some documents have multiple
    /// values.
    /// </summary>
    public virtual void TestMultiDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("field", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("field", 0));
        doc.Add(new SortedNumericDocValuesField("field", 10));
        writer.AddDocument(doc);
        TestIndexSortOptimizationDeactivated(writer);
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Weight#count must not use the index sort when a document has multiple values: the index sort
    /// only reflects one value per document (the min by default), but the range query matches a
    /// document if any of its values is in range.
    /// </summary>
    public void TestCountWithMultiValuedField()
    {
        foreach (bool withMissingDoc in new bool[] { false, true })
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            iwc.SetIndexSort(new Sort(new SortedNumericSortField("field", SortField.Type.LONG)));
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);

            if (withMissingDoc)
            {
                // sorts as the missing value 0, which is outside the query range
                writer.AddDocument(CreateMissingValueDocument());
            }
            // these sort by their min value (1, 2 and 60) but match [50, 200] through their max value
            long[][] docs = new long[][] { new long[] { 1, 100 }, new long[] { 2, 3 }, new long[] { 60, 70 } };
            foreach (long[] values in docs)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                foreach (long value in values)
                {
                    doc.Add(new SortedNumericDocValuesField("field", value));
                }

                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);

            IndexReader reader = writer.GetReader();
            IndexSearcher searcher = NewSearcher(reader, false);

            Query query = CreateQuery("field", 50, 200);
            AssertEquals(2, searcher.Count(SortedNumericDocValuesField.NewSlowRangeQuery("field", 50, 200)));
            AssertEquals(2, searcher.Count(query));

            // the index sort can't be used and the fallback has no cheap count
            Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
            foreach (LeafReaderContext context in searcher.GetLeafContexts())
            {
                AssertEquals(-1, weight.Count(context));
            }

            writer.Dispose();
            reader.Dispose();
            dir.Dispose();
        }
    }

    /// <summary>
    /// With a parent field only the blocks are sorted, by the sort key of their parent, so the values
    /// by doc ID don't follow the sort order. Neither the doc values binary search nor the doc-ID
    /// range derived from the points can be used then.
    /// </summary>
    public void TestBlocksChildrenWithoutValue()
    {
        // blocks [child, parent] with the parents added as 20, 10, 30; sorted by parent value, the
        // values by doc ID are [missing, 10, missing, 20, missing, 30]
        foreach (bool withPoints in new bool[] { false, true })
        {
            DoTestBlocks(withPoints, new long[][] { new long[] { 0, -1, 1, 20 }, new long[] { 2, -1, 3, 10 }, new long[] { 4, -1, 5, 30 } }, new long[] { -1, 20, -1, 10, -1, 30 }, 10, 30);
        }
    }

    public void TestBlocksChildrenWithValue()
    {
        // blocks [child 2, parent 1] and [child 0, parent 0]: values by doc ID are [0, 0, 2, 1]
        foreach (bool withPoints in new bool[] { false, true })
        {
            DoTestBlocks(withPoints, new long[][] { new long[] { 0, 2, 1, 1 }, new long[] { 2, 0, 3, 0 } }, new long[] { 2, 1, 0, 0 }, 0, 2);
        }
    }

    /// <param name = "blocks">one {child id, child value, parent id, parent value} per block; a negative value
    /// means the document has no value</param>
    /// <param name = "valuesById">the value of each document, by id, with -1 for none</param>
    private void DoTestBlocks(bool withPoints, long[][] blocks, long[] valuesById, long minValue, long maxValue)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetParentField("parent");
        iwc.SetIndexSort(new Sort(new SortedNumericSortField("field", SortField.Type.LONG)));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        foreach (long[] block in blocks)
        {
            Lucene.Document.Document child = new Lucene.Document.Document();
            child.Add(new StoredField("id", (int)block[0]));
            AddValue(child, block[1], withPoints);
            Lucene.Document.Document parent = new Lucene.Document.Document();
            parent.Add(new StoredField("id", (int)block[2]));
            AddValue(parent, block[3], withPoints);
            writer.AddDocuments(ListUtils.Of(child, parent));
        }

        writer.ForceMerge(1);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);

        for (long lower = minValue - 1; lower <= maxValue + 1; ++lower)
        {
            for (long upper = lower; upper <= maxValue + 1; ++upper)
            {
                HashSet<int> expected = new HashSet<int>();
                for (int id = 0; id < valuesById.Length; ++id)
                {
                    if (valuesById[id] >= 0 && valuesById[id] >= lower && valuesById[id] <= upper)
                    {
                        expected.Add(id);
                    }
                }

                Query query = CreateQuery("field", lower, upper);
                HashSet<int> actual = new HashSet<int>();
                foreach (ScoreDoc scoreDoc in searcher.Search(query, 10).scoreDocs)
                {
                    actual.Add(searcher.StoredFields().Document(scoreDoc.doc).GetField("id").NumericValue().IntValue());
                }

                string message = "withPoints=" + JavaText.Format(withPoints) + " [" + lower + "," + upper + "]";
                AssertEquals(message, expected, actual);
                AssertEquals(message, expected.Count, searcher.Count(query));
            }
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private static void AddValue(Lucene.Document.Document doc, long value, bool withPoints)
    {
        if (value >= 0)
        {
            doc.Add(new SortedNumericDocValuesField("field", value));
            if (withPoints)
            {
                doc.Add(new LongPoint("field", value));
            }
        }
    }

    public virtual void TestIndexSortOptimizationDeactivated(RandomIndexWriter writer)
    {
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = CreateQuery("field", 0, 0);
        Weight weight = query.CreateWeight(searcher, ScoreMode.TOP_SCORES, 1.0F);
        // Check that the two-phase iterator is not null, indicating that we've fallen
        // back to SortedNumericDocValuesField.newSlowRangeQuery.
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            Scorer scorer = weight.Scorer(context);
            AssertNotNull(scorer.TwoPhaseIterator());
        }

        reader.Dispose();
    }

    public virtual void TestFallbackCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("field", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("field", 10));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // we use an unrealistic query that exposes its own Weight#count
        Query fallbackQuery = MatchNoDocsQuery.INSTANCE;
        // the index is not sorted on this field, the fallback query is used
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("another", 1, 42, fallbackQuery);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(0, weight.Count(context));
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCompareCount()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            bool enableMissingValue = Random().NextBoolean();
            long? missingValue = null;
            if (enableMissingValue)
            {
                missingValue = Random().NextBoolean() ? TestUtil.NextLong(Random(), -100, 10000) : (Random().NextBoolean() ? long.MinValue : long.MaxValue);
            }

            SortField sortField = new SortedNumericSortField("field", SortField.Type.LONG, false, SortedNumericSelector.Type.MIN, missingValue);
            iwc.SetIndexSort(new Sort(sortField));
            RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                int numValues = TestUtil.NextInt(Random(), 0, 1);
                for (int j = 0; j < numValues; ++j)
                {
                    long value = TestUtil.NextLong(Random(), -100, 10000);
                    doc = CreateSNDVAndPointDocument("field", value);
                }

                writer.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                writer.DeleteDocuments(LongPoint.NewRangeQuery("field", 0L, 10L));
            }

            IndexReader reader = writer.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            writer.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                long min = Random().NextBoolean() ? long.MinValue : TestUtil.NextLong(Random(), -100, 10000);
                long max = Random().NextBoolean() ? long.MaxValue : TestUtil.NextLong(Random(), -100, 10000);
                Query q1 = LongPoint.NewRangeQuery("field", min, max);
                Query fallbackQuery = LongPoint.NewRangeQuery("field", min, max);
                Query q2 = new IndexSortSortedNumericDocValuesRangeQuery("field", min, max, fallbackQuery);
                Weight weight1 = q1.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
                Weight weight2 = q2.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
                AssertSameCount(weight1, weight2, searcher);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private void AssertSameCount(Weight weight1, Weight weight2, IndexSearcher searcher)
    {
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(weight1.Count(context), weight2.Count(context));
        }
    }

    public virtual void TestCountBoundary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        bool useLower = Random().NextBoolean();
        long lowerValue = 1;
        long upperValue = 100;
        SortField sortField = new SortedNumericSortField("field", SortField.Type.LONG, false, SortedNumericSelector.Type.MIN, useLower ? lowerValue : upperValue);
        Sort indexSort = new Sort(sortField);
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        writer.AddDocument(CreateSNDVAndPointDocument("field", Random().NextLong(lowerValue, upperValue)));
        writer.AddDocument(CreateSNDVAndPointDocument("field", Random().NextLong(lowerValue, upperValue)));
        // missingValue
        writer.AddDocument(CreateMissingValueDocument());
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query fallbackQuery = LongPoint.NewRangeQuery("field", lowerValue, upperValue);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field", lowerValue, upperValue, fallbackQuery);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        int count = 0;
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            count += weight.Count(context);
        }

        AssertEquals(2, count);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    private Lucene.Document.Document CreateMissingValueDocument()
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "fox", Field.Store.YES));
        return doc;
    }

    private Lucene.Document.Document CreateSNDVAndPointDocument(string field, long value)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField(field, value));
        doc.Add(new LongPoint(field, value));
        return doc;
    }

    private Lucene.Document.Document CreateDocument(string field, long value)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField(field, value));
        return doc;
    }

    private Query CreateQuery(string field, long lowerValue, long upperValue)
    {
        Query fallbackQuery = SortedNumericDocValuesField.NewSlowRangeQuery(field, lowerValue, upperValue);
        return new IndexSortSortedNumericDocValuesRangeQuery(field, lowerValue, upperValue, fallbackQuery);
    }

    public virtual void TestCountWithBkdAsc()
    {
        DoTestCountWithBkd(false);
    }

    public virtual void TestCountWithBkdDesc()
    {
        DoTestCountWithBkd(true);
    }

    public virtual void DoTestCountWithBkd(bool reverse)
    {
        string filedName = "field";
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField(filedName, SortField.Type.LONG, reverse));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        AddDocWithBkd(writer, filedName, 7, 500);
        AddDocWithBkd(writer, filedName, 5, 600);
        AddDocWithBkd(writer, filedName, 11, 700);
        AddDocWithBkd(writer, filedName, 13, 800);
        AddDocWithBkd(writer, filedName, 9, 900);
        writer.Flush();
        writer.ForceMerge(1);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // Both bounds exist in the dataset
        Query fallbackQuery = LongPoint.NewRangeQuery(filedName, 7, 9);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 7, 9, fallbackQuery);
        Weight weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1400, weight.Count(context));
        }

        // Both bounds do not exist in the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 6, 10);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 6, 10, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1400, weight.Count(context));
        }

        // Min bound exists in the dataset, not the max
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 7, 10);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 7, 10, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1400, weight.Count(context));
        }

        // Min bound doesn't exist in the dataset, max does
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 6, 9);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 6, 9, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1400, weight.Count(context));
        }

        // Min bound is the min value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 5, 8);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 5, 8, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1100, weight.Count(context));
        }

        // Min bound is less than min value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 4, 8);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 4, 8, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1100, weight.Count(context));
        }

        // Max bound is the max value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 10, 13);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 10, 13, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1500, weight.Count(context));
        }

        // Max bound is greater than max value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 10, 14);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 10, 14, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(1500, weight.Count(context));
        }

        // Everything matches
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 2, 14);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 2, 14, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(3500, weight.Count(context));
        }

        // Bounds equal to min/max values of the dataset, everything matches
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 2, 14);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 2, 14, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(3500, weight.Count(context));
        }

        // Bounds are less than the min value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 2, 3);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 2, 3, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(0, weight.Count(context));
        }

        // Bounds are greater than the max value of the dataset
        fallbackQuery = LongPoint.NewRangeQuery(filedName, 14, 15);
        query = new IndexSortSortedNumericDocValuesRangeQuery(filedName, 14, 15, fallbackQuery);
        weight = query.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
        foreach (LeafReaderContext context in searcher.GetLeafContexts())
        {
            AssertEquals(0, weight.Count(context));
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomCountWithBkdAsc()
    {
        DoTestRandomCountWithBkd(false);
    }

    public virtual void TestRandomCountWithBkdDesc()
    {
        DoTestRandomCountWithBkd(true);
    }

    private void DoTestRandomCountWithBkd(bool reverse)
    {
        string filedName = "field";
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField(filedName, SortField.Type.LONG, reverse));
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Random random = Random();
        for (int i = 0; i < 100; i++)
        {
            AddDocWithBkd(writer, filedName, random.NextInt(1000), random.NextInt(1000));
        }

        writer.Flush();
        writer.ForceMerge(1);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        for (int i = 0; i < 100; i++)
        {
            int random1 = random.NextInt(1100);
            int random2 = random.NextInt(1100);
            int low = Math.Min(random1, random2);
            int upper = Math.Max(random1, random2);
            Query rangeQuery = LongPoint.NewRangeQuery(filedName, low, upper);
            Query indexSortRangeQuery = new IndexSortSortedNumericDocValuesRangeQuery(filedName, low, upper, rangeQuery);
            Weight indexSortRangeQueryWeight = indexSortRangeQuery.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
            Weight rangeQueryWeight = rangeQuery.CreateWeight(searcher, ScoreMode.COMPLETE, 1.0F);
            foreach (LeafReaderContext context in searcher.GetLeafContexts())
            {
                AssertEquals(rangeQueryWeight.Count(context), indexSortRangeQueryWeight.Count(context));
            }
        }

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that the binary-search optimization activates when the primary index sort field has a
    /// single constant value (detected as a no-op via its skip index), promoting the secondary field
    /// to effective primary and enabling direct doc-ID range iteration without a two-phase iterator.
    /// </summary>
    public void TestNoOpPrimarySort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("field1", SortField.Type.LONG), /* constant → no-op via skipper */ new SortField("field2", SortField.Type.LONG)); // varying → effective primary
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NumericDocValuesField.IndexedField("field1", 42)); // constant; skip index present
            doc.Add(NumericDocValuesField.IndexedField("field2", i)); // varying
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();

        // field1 has a single distinct value, so getPrimarySortField skips it and returns field2.
        // The binary-search optimization should activate for the query on field2, producing a plain
        // range iterator with no two-phase iterator.
        Query fallback = SortedNumericDocValuesField.NewSlowRangeQuery("field2", 3, 7);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field2", 3, 7, fallback);
        Weight weight = query.CreateWeight(searcher, ScoreMode.TOP_SCORES, 1.0F);
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            Scorer scorer = weight.Scorer(context);
            AssertNotNull(scorer);
            AssertNull("binary-search optimization should be active when primary sort is a no-op", scorer.TwoPhaseIterator());
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Verifies that the binary-search optimization activates when the primary index sort field has no
    /// values in the segment at all (detected as a no-op via FieldInfos), promoting the secondary
    /// field to effective primary.
    /// </summary>
    public void TestMissingPrimarySort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("field1", SortField.Type.LONG), /* absent → no-op via FieldInfos check */ new SortField("field2", SortField.Type.LONG)); // varying → effective primary
        iwc.SetIndexSort(indexSort);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // field1 intentionally absent: no FieldInfo in segment → detected as no-op
            doc.Add(NumericDocValuesField.IndexedField("field2", i));
            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();

        // field1 has no FieldInfo, so getPrimarySortField skips it and returns field2.
        // The binary-search optimization should activate for the query on field2.
        Query fallback = SortedNumericDocValuesField.NewSlowRangeQuery("field2", 3, 7);
        Query query = new IndexSortSortedNumericDocValuesRangeQuery("field2", 3, 7, fallback);
        Weight weight = query.CreateWeight(searcher, ScoreMode.TOP_SCORES, 1.0F);
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            Scorer scorer = weight.Scorer(context);
            AssertNotNull(scorer);
            AssertNull("binary-search optimization should be active when primary sort field has no values", scorer.TwoPhaseIterator());
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void AddDocWithBkd(RandomIndexWriter indexWriter, string field, long value, int repeat)
    {
        for (int i = 0; i < repeat; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new SortedNumericDocValuesField(field, value));
            doc.Add(new LongPoint(field, value));
            indexWriter.AddDocument(doc);
        }
    }
}