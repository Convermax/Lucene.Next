using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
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

namespace Lucene.Misc.Search;
using LongDocValuesStats = Lucene.Misc.Search.IDocValuesStats.LongDocValuesStats;
using DoubleDocValuesStats = Lucene.Misc.Search.IDocValuesStats.DoubleDocValuesStats;
using SortedLongDocValuesStats = Lucene.Misc.Search.IDocValuesStats.SortedLongDocValuesStats;
using SortedDoubleDocValuesStats = Lucene.Misc.Search.IDocValuesStats.SortedDoubleDocValuesStats;
using SortedDocValuesStats = Lucene.Misc.Search.IDocValuesStats.SortedDocValuesStats;
using SortedSetDocValuesStats = Lucene.Misc.Search.IDocValuesStats.SortedSetDocValuesStats;
public class TestDocValuesStatsCollector : LuceneTestCase
{
    public virtual void TestNoDocsWithField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
        {
            int numDocs = TestUtil.NextInt(Random(), 1, 100);
            for (int i = 0; i < numDocs; i++)
            {
                indexWriter.AddDocument(new Lucene.Document.Document());
            }

            using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                LongDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<long, LongDocValuesStats>((() => new LongDocValuesStats("foo"))));
                AssertEquals(0, stats.Count());
                AssertEquals(numDocs, stats.Missing());
            }
        }
    }

    public virtual void TestOneDoc()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
        {
            string field = "numeric";
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField(field, 1));
            doc.Add(new StringField("id", "doc1", Field.Store.NO));
            indexWriter.AddDocument(doc);
            using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                LongDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<long, LongDocValuesStats>((() => new LongDocValuesStats(field))));
                AssertEquals(1, stats.Count());
                AssertEquals(0, stats.Missing());
                AssertEquals(1, stats.Max());
                AssertEquals(1, stats.Min());
                AssertEquals(1, stats.Sum());
                AssertEquals(1, stats.Mean(), 0.0001);
                AssertEquals(0, stats.Variance(), 0.0001);
                AssertEquals(0, stats.Stdev(), 0.0001);
            }
        }
    }

    public virtual void TestDocsWithLongValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
            {
                string field = "numeric";
                int numDocs = TestUtil.NextInt(Random(), 1, 100);
                long[] docValues = new long[numDocs];
                int nextVal = 1;
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextBoolean())
                    {
                        doc.Add(new NumericDocValuesField(field, nextVal));
                        doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                        docValues[i] = nextVal;
                        ++nextVal;
                    }

                    indexWriter.AddDocument(doc);
                }

                // 20% of cases delete some docs
                if (Random().NextDouble() < 0.2)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        if (Random().NextBoolean())
                        {
                            indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                            docValues[i] = 0;
                        }
                    }
                }

                using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    LongDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<long, LongDocValuesStats>((() => new LongDocValuesStats(field))));
                    int expCount = (int)(DummyArrays.Stream(docValues).Filter(((v) => v > 0)).Count());
                    AssertEquals(expCount, stats.Count());
                    int numDocsWithoutField = (int)(GetZeroValues(docValues).Count());
                    AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                    if (stats.Count() > 0)
                    {
                        J2N.LongSummaryStatistics sumStats = GetPositiveValues(docValues).SummaryStatistics();
                        AssertEquals(sumStats.Max, stats.Max());
                        AssertEquals(sumStats.Min, stats.Min());
                        AssertEquals(sumStats.Average, stats.Mean(), 0.00001);
                        AssertEquals(sumStats.Sum, stats.Sum());
                        double variance = ComputeVariance(docValues, stats.mean, stats.Count());
                        AssertEquals(variance, stats.Variance(), 0.00001);
                        AssertEquals(Math.Sqrt(variance), stats.Stdev(), 0.00001);
                    }
                }
            }
        }
    }

    public virtual void TestDocsWithDoubleValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
            {
                string field = "numeric";
                int numDocs = TestUtil.NextInt(Random(), 1, 100);
                double[] docValues = new double[numDocs];
                double nextVal = 1.0;
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextBoolean())
                    {
                        doc.Add(new DoubleDocValuesField(field, nextVal));
                        doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                        docValues[i] = nextVal;
                        ++nextVal;
                    }

                    indexWriter.AddDocument(doc);
                }

                // 20% of cases delete some docs
                if (Random().NextDouble() < 0.2)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        if (Random().NextBoolean())
                        {
                            indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                            docValues[i] = 0;
                        }
                    }
                }

                using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    DoubleDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<double, DoubleDocValuesStats>((() => new DoubleDocValuesStats(field))));
                    int expCount = (int)(DummyArrays.Stream(docValues).Filter(((v) => v > 0)).Count());
                    AssertEquals(expCount, stats.Count());
                    int numDocsWithoutField = (int)(GetZeroValues(docValues).Count());
                    AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                    if (stats.Count() > 0)
                    {
                        J2N.DoubleSummaryStatistics sumStats = GetPositiveValues(docValues).SummaryStatistics();
                        AssertEquals(sumStats.Max, stats.Max(), 0.00001);
                        AssertEquals(sumStats.Min, stats.Min(), 0.00001);
                        AssertEquals(sumStats.Average, stats.Mean(), 0.00001);
                        AssertEquals(sumStats.Sum, stats.Sum(), 0.00001);
                        double variance = ComputeVariance(docValues, stats.mean, stats.Count());
                        AssertEquals(variance, stats.Variance(), 0.00001);
                        AssertEquals(Math.Sqrt(variance), stats.Stdev(), 0.00001);
                    }
                }
            }
        }
    }

    public virtual void TestDoubleExtrema()
    {
        foreach (bool sorted in new bool[] { false, true })
        {
            foreach (double[] values in new double[][] { new double[] { -5, -3, -4 }, new double[] { 0.0 }, new double[] { double.NegativeInfinity }, new double[] { double.PositiveInfinity } })
            {
                using (Lucene.Store.Directory dir = NewDirectory())
                using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir))
                {
                    foreach (double value in values)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(sorted ? new SortedNumericDocValuesField("double", BitConverter.DoubleToInt64Bits(value)) : new DoubleDocValuesField("double", value));
                        writer.AddDocument(doc);
                    }
                    using (Lucene.Index.DirectoryReader reader = writer.GetReader())
                    {
                        DocValuesStatsCollectorManager<double, DocValuesStats<double>> manager = new DocValuesStatsCollectorManager<double, DocValuesStats<double>>(() => sorted ? (DocValuesStats<double>)new SortedDoubleDocValuesStats("double") : new DoubleDocValuesStats("double"));
                        DocValuesStats<double> stats = NewSearcher(reader).Search(MatchAllDocsQuery.INSTANCE, manager);
                        J2N.DoubleSummaryStatistics expected = new J2N.DoubleStream(values).SummaryStatistics();
                        AssertEquals(expected.Count, stats.Count());
                        AssertEquals(expected.Min, stats.Min(), 0.0);
                        AssertEquals(expected.Max, stats.Max(), 0.0);
                    }
                }
            }
        }
    }

    public virtual void TestDocsWithMultipleLongValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
            {
                string field = "numeric";
                int numDocs = TestUtil.NextInt(Random(), 1, 100);
                long[][] docValues = new long[numDocs][];
                long nextVal = 1;
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextBoolean())
                    {
                        int numValues = TestUtil.NextInt(Random(), 1, 5);
                        docValues[i] = new long[numValues];
                        for (int j = 0; j < numValues; j++)
                        {
                            doc.Add(new SortedNumericDocValuesField(field, nextVal));
                            docValues[i][j] = nextVal;
                            ++nextVal;
                        }

                        doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                    }

                    indexWriter.AddDocument(doc);
                }

                // 20% of cases delete some docs
                if (Random().NextDouble() < 0.2)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        if (Random().NextBoolean())
                        {
                            indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                            docValues[i] = null;
                        }
                    }
                }

                using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    SortedLongDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<long, SortedLongDocValuesStats>((() => new SortedLongDocValuesStats(field))));
                    AssertEquals(NonNull(docValues).Count(), stats.Count());
                    int numDocsWithoutField = (int)(IsNull(docValues).Count());
                    AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                    if (stats.Count() > 0)
                    {
                        J2N.LongSummaryStatistics sumStats = FilterAndFlatValues(docValues, ((v) => v != null)).SummaryStatistics();
                        AssertEquals(sumStats.Max, stats.Max());
                        AssertEquals(sumStats.Min, stats.Min());
                        AssertEquals(sumStats.Average, stats.Mean(), 0.00001);
                        AssertEquals(sumStats.Sum, stats.Sum());
                        AssertEquals(sumStats.Count, stats.ValuesCount());
                        double variance = ComputeVariance(FilterAndFlatValues(docValues, ((v) => v != null)), stats.mean, stats.Count());
                        AssertEquals(variance, stats.Variance(), 0.00001);
                        AssertEquals(Math.Sqrt(variance), stats.Stdev(), 0.00001);
                    }
                }
            }
        }
    }

    public virtual void TestDocsWithMultipleDoubleValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
            {
                string field = "numeric";
                int numDocs = TestUtil.NextInt(Random(), 1, 100);
                double[][] docValues = new double[numDocs][];
                double nextVal = 1;
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextBoolean())
                    {
                        int numValues = TestUtil.NextInt(Random(), 1, 5);
                        docValues[i] = new double[numValues];
                        for (int j = 0; j < numValues; j++)
                        {
                            doc.Add(new SortedNumericDocValuesField(field, BitConversion.DoubleToRawInt64Bits(nextVal)));
                            docValues[i][j] = nextVal;
                            ++nextVal;
                        }

                        doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                    }

                    indexWriter.AddDocument(doc);
                }

                // 20% of cases delete some docs
                if (Random().NextDouble() < 0.2)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        if (Random().NextBoolean())
                        {
                            indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                            docValues[i] = null;
                        }
                    }
                }

                using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    SortedDoubleDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<double, SortedDoubleDocValuesStats>((() => new SortedDoubleDocValuesStats(field))));
                    AssertEquals(NonNull(docValues).Count(), stats.Count());
                    int numDocsWithoutField = (int)(IsNull(docValues).Count());
                    AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                    if (stats.Count() > 0)
                    {
                        J2N.DoubleSummaryStatistics sumStats = FilterAndFlatValues(docValues, ((v) => v != null)).SummaryStatistics();
                        AssertEquals(sumStats.Max, stats.Max(), 0.00001);
                        AssertEquals(sumStats.Min, stats.Min(), 0.00001);
                        AssertEquals(sumStats.Average, stats.Mean(), 0.00001);
                        AssertEquals(sumStats.Sum, stats.Sum(), 0.00001);
                        AssertEquals(sumStats.Count, stats.ValuesCount());
                        double variance = ComputeVariance(FilterAndFlatValues(docValues, ((v) => v != null)), stats.mean, stats.Count());
                        AssertEquals(variance, stats.Variance(), 0.00001);
                        AssertEquals(Math.Sqrt(variance), stats.Stdev(), 0.00001);
                    }
                }
            }
        }
    }

    public virtual void TestDocsWithSortedValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
        {
            string field = "sorted";
            int numDocs = TestUtil.NextInt(Random(), 1, 100);
            BytesRef[] docValues = new BytesRef[numDocs];
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (Random().NextBoolean())
                {
                    // not all documents have a value
                    BytesRef val = TestUtil.RandomBinaryTerm(Random());
                    doc.Add(new SortedDocValuesField(field, val));
                    doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                    docValues[i] = val;
                }

                indexWriter.AddDocument(doc);
            }

            // 20% of cases delete some docs
            if (Random().NextDouble() < 0.2)
            {
                for (int i = 0; i < numDocs; i++)
                {
                    if (Random().NextBoolean())
                    {
                        indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                        docValues[i] = null;
                    }
                }
            }

            using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                SortedDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<BytesRef, SortedDocValuesStats>((() => new SortedDocValuesStats(field))));
                int expCount = (int)(NonNull(docValues).Count());
                AssertEquals(expCount, stats.Count());
                int numDocsWithoutField = (int)(IsNull(docValues).Count());
                AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                if (stats.Count() > 0)
                {
                    AssertEquals(NonNull(docValues).Min(WrapperUtils.Create<BytesRef>((l, r) => l.CompareTo(r))).Get(), stats.Min());
                    AssertEquals(NonNull(docValues).Max(WrapperUtils.Create<BytesRef>((l, r) => l.CompareTo(r))).Get(), stats.Max());
                }
            }
        }
    }

    public virtual void TestDocsWithSortedSetValues()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter indexWriter = new RandomIndexWriter(Random(), dir))
        {
            string field = "sorted";
            int numDocs = TestUtil.NextInt(Random(), 1, 100);
            BytesRef[][] docValues = new BytesRef[numDocs][];
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (Random().NextBoolean())
                {
                    // not all documents have a value
                    int numValues = TestUtil.NextInt(Random(), 1, 5);
                    docValues[i] = new BytesRef[numValues];
                    for (int j = 0; j < numValues; j++)
                    {
                        BytesRef val = TestUtil.RandomBinaryTerm(Random());
                        doc.Add(new SortedSetDocValuesField(field, val));
                        docValues[i][j] = val;
                    }

                    doc.Add(new StringField("id", "doc" + i, Field.Store.NO));
                }

                indexWriter.AddDocument(doc);
            }

            // 20% of cases delete some docs
            if (Random().NextDouble() < 0.2)
            {
                for (int i = 0; i < numDocs; i++)
                {
                    if (Random().NextBoolean())
                    {
                        indexWriter.DeleteDocuments(new Term("id", "doc" + i));
                        docValues[i] = null;
                    }
                }
            }

            using (Lucene.Index.DirectoryReader reader = indexWriter.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                SortedSetDocValuesStats stats = searcher.Search(MatchAllDocsQuery.INSTANCE, new DocValuesStatsCollectorManager<BytesRef, SortedSetDocValuesStats>((() => new SortedSetDocValuesStats(field))));
                int expCount = (int)(NonNull(docValues).Count());
                AssertEquals(expCount, stats.Count());
                int numDocsWithoutField = (int)(IsNull(docValues).Count());
                AssertEquals(ComputeExpMissing(numDocsWithoutField, numDocs, reader), stats.Missing());
                if (stats.Count() > 0)
                {
                    AssertEquals(NonNull(docValues).FlatMap(v=>v.Stream()).Min(WrapperUtils.Create<BytesRef>((l, r) => l.CompareTo(r))).Get(), stats.Min());
                    AssertEquals(NonNull(docValues).FlatMap(v=>v.Stream()).Max(WrapperUtils.Create<BytesRef>((l, r) => l.CompareTo(r))).Get(), stats.Max());
                }
            }
        }
    }

    private static LongStream GetPositiveValues(long[] values)
    {
        return DummyArrays.Stream(values).Filter(((v) => v > 0));
    }

    private static DoubleStream GetPositiveValues(double[] values)
    {
        return DummyArrays.Stream(values).Filter(((v) => v > 0));
    }

    private static LongStream GetZeroValues(long[] values)
    {
        return DummyArrays.Stream(values).Filter(((v) => v == 0));
    }

    private static DoubleStream GetZeroValues(double[] values)
    {
        return DummyArrays.Stream(values).Filter(((v) => v == 0));
    }

    private static double ComputeVariance(long[] values, double mean, int count)
    {
        return GetPositiveValues(values).MapToDouble(((v) => (v - mean) * (v - mean))).Sum() / count;
    }

    private static double ComputeVariance(double[] values, double mean, int count)
    {
        return GetPositiveValues(values).Map(((v) => (v - mean) * (v - mean))).Sum() / count;
    }

    private static LongStream FilterAndFlatValues(long[][] values, Predicate<long[]> p)
    {
        return NonNull(values).FlatMapToLong(v=>v.Stream());
    }

    private static DoubleStream FilterAndFlatValues(double[][] values, Predicate<double[]> p)
    {
        return NonNull(values).FlatMapToDouble(v => v.Stream());
    }

    private static double ComputeVariance(LongStream values, double mean, int count)
    {
        return values.MapToDouble(((v) => (v - mean) * (v - mean))).Sum() / count;
    }

    private static double ComputeVariance(DoubleStream values, double mean, int count)
    {
        return values.Map(((v) => (v - mean) * (v - mean))).Sum() / count;
    }

    private static Stream<T> NonNull<T>(T[] values)
    {
        return FilterValues(values, Objects.NonNull);
    }

    private static Stream<T> IsNull<T>(T[] values)
    {
        return FilterValues(values, Objects.IsNull);
    }

    private static Stream<T> FilterValues<T>(T[] values, Predicate<T> p)
    {
        return DummyArrays.Stream(values).Filter(p);
    }

    private static int ComputeExpMissing(int numDocsWithoutField, int numIndexedDocs, IndexReader reader)
    {
        // The number of missing documents equals the number of docs without the field (not indexed with
        // it, or were
        // deleted). However, in case we deleted all documents in a segment before the reader was
        // opened, there will be
        // a mismatch between numDocs (how many we indexed) to reader.maxDoc(), so compensate for that.
        return numDocsWithoutField - reader.NumDeletedDocs() - (numIndexedDocs - reader.MaxDoc());
    }
}