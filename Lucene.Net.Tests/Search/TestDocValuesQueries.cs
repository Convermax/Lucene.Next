using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene90;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestDocValuesQueries : LuceneTestCase
{
    private Codec GetCodec()
    {
        // small interval size to test with many intervals
        return TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(Random().NextInt(4, 16)));
    }

    public virtual void TestDuelPointRangeSortedNumericRangeQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(true, 1, false);
    }

    public virtual void TestDuelPointRangeSortedNumericRangeWithSlipperQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(true, 1, true);
    }

    public virtual void TestDuelPointRangeMultivaluedSortedNumericRangeQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(true, 3, false);
    }

    public virtual void TestDuelPointRangeMultivaluedSortedNumericRangeWithSkipperQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(true, 3, true);
    }

    public virtual void TestDuelPointRangeNumericRangeQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(false, 1, false);
    }

    public virtual void TestDuelPointRangeNumericRangeWithSkipperQuery()
    {
        DoTestDuelPointRangeNumericRangeQuery(false, 1, true);
    }

    public virtual void TestDuelPointNumericSortedWithSkipperRangeQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, Random().NextBoolean())));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, config);
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            long value = TestUtil.NextLong(Random(), -100, 10000);
            doc.Add(NumericDocValuesField.IndexedField("dv", value));
            doc.Add(new LongPoint("idx", value));
            iw.AddDocument(doc);
        }

        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader, false);
        iw.Dispose();
        for (int i = 0; i < 100; ++i)
        {
            long min = Random().NextBoolean() ? long.MinValue : TestUtil.NextLong(Random(), -100, 10000);
            long max = Random().NextBoolean() ? long.MaxValue : TestUtil.NextLong(Random(), -100, 10000);
            Query q1 = LongPoint.NewRangeQuery("idx", min, max);
            Query q2 = NumericDocValuesField.NewSlowRangeQuery("dv", min, max);
            AssertSameMatches(searcher, q1, q2, false);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void DoTestDuelPointRangeNumericRangeQuery(bool sortedNumeric, int maxValuesPerDoc, bool skypper)
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw;
            if (sortedNumeric || Random().NextBoolean())
            {
                iw = new RandomIndexWriter(Random(), dir);
            }
            else
            {
                Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
                config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, Random().NextBoolean())));
                iw = new RandomIndexWriter(Random(), dir, config);
            }

            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                int numValues = TestUtil.NextInt(Random(), 0, maxValuesPerDoc);
                for (int j = 0; j < numValues; ++j)
                {
                    long value = TestUtil.NextLong(Random(), -100, 10000);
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

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(LongPoint.NewRangeQuery("idx", 0L, 10L));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader, false);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                long min = Random().NextBoolean() ? long.MinValue : TestUtil.NextLong(Random(), -100, 10000);
                long max = Random().NextBoolean() ? long.MaxValue : TestUtil.NextLong(Random(), -100, 10000);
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

                AssertSameMatches(searcher, q1, q2, false);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private void DoTestDuelPointRangeSortedRangeQuery(bool sortedSet, int maxValuesPerDoc, bool skypper)
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw;
            if (sortedSet || Random().NextBoolean())
            {
                iw = new RandomIndexWriter(Random(), dir);
            }
            else
            {
                Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
                config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.STRING, Random().NextBoolean())));
                iw = new RandomIndexWriter(Random(), dir, config);
            }

            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                int numValues = TestUtil.NextInt(Random(), 0, maxValuesPerDoc);
                for (int j = 0; j < numValues; ++j)
                {
                    long value = TestUtil.NextLong(Random(), -100, 10000);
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

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(LongPoint.NewRangeQuery("idx", 0L, 10L));
            }

            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader, false);
            iw.Dispose();
            for (int i = 0; i < 100; ++i)
            {
                long min = Random().NextBoolean() ? long.MinValue : TestUtil.NextLong(Random(), -100, 10000);
                long max = Random().NextBoolean() ? long.MaxValue : TestUtil.NextLong(Random(), -100, 10000);
                byte[] encodedMin = new byte[sizeof(long) ];
                byte[] encodedMax = new byte[sizeof(long) ];
                LongPoint.EncodeDimension(min, encodedMin, 0);
                LongPoint.EncodeDimension(max, encodedMax, 0);
                bool includeMin = true;
                bool includeMax = true;
                if (Random().NextBoolean())
                {
                    includeMin = false;
                    min++;
                }

                if (Random().NextBoolean())
                {
                    includeMax = false;
                    max--;
                }

                Query q1 = LongPoint.NewRangeQuery("idx", min, max);
                Query q2;
                if (sortedSet)
                {
                    q2 = SortedSetDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && Random().NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && Random().NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
                }
                else
                {
                    q2 = SortedDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && Random().NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && Random().NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
                }

                AssertSameMatches(searcher, q1, q2, false);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestDuelPointRangeSortedSetRangeQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(true, 1, false);
    }

    public virtual void TestDuelPointRangeSortedSetRangeSkipperQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(true, 1, true);
    }

    public virtual void TestDuelPointRangeMultivaluedSortedSetRangeQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(true, 3, false);
    }

    public virtual void TestDuelPointRangeMultivaluedSortedSetRangeSkipperQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(true, 3, true);
    }

    public virtual void TestDuelPointRangeSortedRangeQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(false, 1, false);
    }

    public virtual void TestDuelPointRangeSortedRangeSkipperQuery()
    {
        DoTestDuelPointRangeSortedRangeQuery(false, 1, true);
    }

    public virtual void TestDuelPointSortedSetSortedWithSkipperRangeQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(GetCodec());
        config.SetIndexSort(new Sort(new SortField("dv", SortField.Type.STRING, Random().NextBoolean())));
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, config);
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            long value = TestUtil.NextLong(Random(), -100, 10000);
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
            long min = Random().NextBoolean() ? long.MinValue : TestUtil.NextLong(Random(), -100, 10000);
            long max = Random().NextBoolean() ? long.MaxValue : TestUtil.NextLong(Random(), -100, 10000);
            byte[] encodedMin = new byte[sizeof(long) ];
            byte[] encodedMax = new byte[sizeof(long) ];
            LongPoint.EncodeDimension(min, encodedMin, 0);
            LongPoint.EncodeDimension(max, encodedMax, 0);
            bool includeMin = true;
            bool includeMax = true;
            if (Random().NextBoolean())
            {
                includeMin = false;
                min++;
            }

            if (Random().NextBoolean())
            {
                includeMax = false;
                max--;
            }

            Query q1 = LongPoint.NewRangeQuery("idx", min, max);
            Query q2 = SortedDocValuesField.NewSlowRangeQuery("dv", min == long.MinValue && Random().NextBoolean() ? null : NewBytesRef(encodedMin), max == long.MaxValue && Random().NextBoolean() ? null : NewBytesRef(encodedMax), includeMin, includeMax);
            AssertSameMatches(searcher, q1, q2, false);
        }

        reader.Dispose();
        dir.Dispose();
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        int maxDoc = searcher.GetIndexReader().MaxDoc();
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        AssertEquals(td1.totalHits.Value(), td2.totalHits.Value());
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

    public virtual void TestMissingField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        foreach (Query query in DummyArrays.AsList(NumericDocValuesField.NewSlowRangeQuery("foo", 2, 4), SortedNumericDocValuesField.NewSlowRangeQuery("foo", 2, 4), SortedDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("abc"), NewBytesRef("bcd"), Random().NextBoolean(), Random().NextBoolean()), SortedSetDocValuesField.NewSlowRangeQuery("foo", NewBytesRef("abc"), NewBytesRef("bcd"), Random().NextBoolean(), Random().NextBoolean())))
        {
            Weight w = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.COMPLETE, 1);
            AssertNull(w.Scorer(searcher.GetIndexReader().Leaves()[0]));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSlowRangeQueryRewrite()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        QueryUtils.CheckEqual(NumericDocValuesField.NewSlowRangeQuery("foo", 10, 1).Rewrite(searcher), new MatchNoDocsQuery());
        QueryUtils.CheckEqual(NumericDocValuesField.NewSlowRangeQuery("foo", long.MinValue, long.MaxValue).Rewrite(searcher), new FieldExistsQuery("foo"));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedNumericNPE()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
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
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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

    public virtual void TestSetEquals()
    {
        AssertEquals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L), NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L));
        AssertEquals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L, 32416190071L), NumericDocValuesField.NewSlowSetQuery("field", 17L, 32416190071L, 42L));
        AssertFalse(NumericDocValuesField.NewSlowSetQuery("field", 42L).Equals(NumericDocValuesField.NewSlowSetQuery("field2", 42L)));
        AssertFalse(NumericDocValuesField.NewSlowSetQuery("field", 17L, 42L).Equals(NumericDocValuesField.NewSlowSetQuery("field", 17L, 32416190071L)));
    }

    public virtual void TestDuelSetVsTermsQuery()
    {
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            IList<long> allNumbers = new List();
            int numNumbers = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 10));
            for (int i = 0; i < numNumbers; ++i)
            {
                allNumbers.Add(Random().NextLong());
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                long number = allNumbers[Random().NextInt(allNumbers.Count)];
                doc.Add(new StringField("text", number.ToString(), Field.Store.NO));
                doc.Add(new NumericDocValuesField("long", number));
                doc.Add(new SortedNumericDocValuesField("twolongs", number));
                doc.Add(new SortedNumericDocValuesField("twolongs", number * 2));
                iw.AddDocument(doc);
            }

            if (numNumbers > 1 && Random().NextBoolean())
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
                float boost = Random().NextFloat() * 10;
                int numQueryNumbers = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 8));
                HashSet<long> queryNumbers = new HashSet();
                HashSet<long> queryNumbersX2 = new HashSet();
                for (int j = 0; j < numQueryNumbers; ++j)
                {
                    long number = allNumbers[Random().NextInt(allNumbers.Count)];
                    queryNumbers.Add(number);
                    queryNumbersX2.Add(2 * number);
                }

                long[] queryNumbersArray = queryNumbers.Stream().MapToLong(@long.LongValue()).ToArray();
                long[] queryNumbersX2Array = queryNumbersX2.Stream().MapToLong(@long.LongValue()).ToArray();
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
}