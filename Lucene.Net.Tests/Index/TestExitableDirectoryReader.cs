using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.ExitableDirectoryReader;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestExitableDirectoryReader : LuceneTestCase
{
    private class TestReader : FilterLeafReader
    {
        private class TestTerms : Org.Apache.Lucene.Index.FilterLeafReader.FilterTerms
        {
            internal TestTerms(Terms @in) : base(@in)
            {
            }

            public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
            {
                return new TestTermsEnum(base.GetEnumerator());
            }
        }

        private class TestTermsEnum : Org.Apache.Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public TestTermsEnum(Org.Apache.Lucene.Index.TermsEnum @in) : base(@in)
            {
            }

            /// <summary>
            /// Sleep between iterations to timeout things.
            /// </summary>
            [SuppressForbidden(reason: "Thread sleep")]
            public override BytesRef Next()
            {
                try
                {
                    // Sleep for 100ms before each .next() call.
                    Thread.Sleep(100);
                }
                catch (InterruptedException e)
                {
                }

                return @in.Next();
            }
        }

        public TestReader(LeafReader reader) : base(reader)
        {
        }

        public override Terms Terms(string field)
        {
            Terms terms = base.Terms(field);
            return terms == null ? null : new TestTerms(terms);
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return @in.GetReaderCacheHelper();
        }
    }

    /// <summary>
    /// Tests timing out of TermsEnum iterations
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestExitableFilterTermsIndexReader()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("default", "one two", Field.Store.YES));
        writer.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("default", "one three", Field.Store.YES));
        writer.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(NewTextField("default", "ones two four", Field.Store.YES));
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader;
        Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader;
        IndexReader reader;
        IndexSearcher searcher;
        Query query = new PrefixQuery(new Term("default", "o"));
        // Set a fairly high timeout value (infinite) and expect the query to complete in that time
        // frame.
        // Not checking the validity of the result, all we are bothered about in this test is the timing
        // out.
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        searcher = new IndexSearcher(reader);
        searcher.Search(query, 10);
        reader.Dispose();
        // Set a really low timeout value (immediate) and expect an Exception
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, ImmediateQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        IndexSearcher slowSearcher = new IndexSearcher(reader);
        ExpectThrows(typeof(ExitingReaderException), (() =>
        {
            slowSearcher.Search(query, 10);
        }));
        reader.Dispose();
        // Set a fairly high timeout value (infinite) and expect the query to complete in that time
        // frame.
        // Not checking the validity of the result, all we are bothered about in this test is the timing
        // out.
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        searcher = new IndexSearcher(reader);
        searcher.Search(query, 10);
        reader.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// Tests time out check sampling of TermsEnum iterations
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestExitableTermsEnumSampleTimeoutCheck()
    {
        using (Org.Apache.Lucene.Store.Directory directory = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random()))))
            {
                for (int i = 0; i < 50; i++)
                {
                    Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
                    d1.Add(NewTextField("default", "term" + i, Field.Store.YES));
                    writer.AddDocument(d1);
                }

                writer.ForceMerge(1);
                writer.Commit();
                Org.Apache.Lucene.Index.DirectoryReader directoryReader;
                Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader;
                IndexReader reader;
                IndexSearcher searcher;
                Query query = new PrefixQuery(new Term("default", "term"));
                // Set a fairly high timeout value (infinite) and expect the query to complete in that time
                // frame.
                // Not checking the validity of the result, but checking the sampling kicks in to reduce the
                // number of timeout check
                CountingQueryTimeout queryTimeout = new CountingQueryTimeout();
                directoryReader = DirectoryReader.Open(directory);
                exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout);
                reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
                searcher = new IndexSearcher(reader);
                searcher.Search(query, 300);
                reader.Dispose();
                // The number of sampled query time out check here depends on two factors:
                // 1. ExitableDirectoryReader.ExitableTermsEnum.NUM_CALLS_PER_TIMEOUT_CHECK
                // 2. MultiTermQueryConstantScoreWrapper.BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD
                AssertEquals(5, queryTimeout.GetShouldExitCallCount());
            }
        }
    }

    /// <summary>
    /// Tests timing out of PointValues queries
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    public virtual void TestExitablePointValuesIndexReader()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(new IntPoint("default", 10));
        writer.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(new IntPoint("default", 100));
        writer.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        d3.Add(new IntPoint("default", 1000));
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader;
        Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader;
        IndexReader reader;
        IndexSearcher searcher;
        Query query = IntPoint.NewRangeQuery("default", 10, 20);
        // Set a fairly high timeout value (infinite) and expect the query to complete in that time
        // frame.
        // Not checking the validity of the result, all we are bothered about in this test is the timing
        // out.
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        searcher = new IndexSearcher(reader);
        searcher.Search(query, 10);
        reader.Dispose();
        // Set a really low timeout value (immediate) and expect an Exception
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, ImmediateQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        IndexSearcher slowSearcher = new IndexSearcher(reader);
        ExpectThrows(typeof(ExitingReaderException), (() =>
        {
            slowSearcher.Search(query, 10);
        }));
        reader.Dispose();
        // Set a fairly high timeout value (infinite) and expect the query to complete in that time
        // frame.
        // Not checking the validity of the result, all we are bothered about in this test is the timing
        // out.
        directoryReader = DirectoryReader.Open(directory);
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
        reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        searcher = new IndexSearcher(reader);
        searcher.Search(query, 10);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestExitableTermsMinAndMax()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        StringField fooField = new StringField("foo", "bar", Field.Store.NO);
        doc.Add(fooField);
        w.AddDocument(doc);
        w.Flush();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(w);
        foreach (LeafReaderContext lfc in directoryReader.Leaves())
        {
            ExitableDirectoryReader.ExitableTerms terms = new AnonymousExitableTerms(lfc.Reader().Terms("foo"), InfiniteQueryTimeout());
            AssertEquals("bar", terms.GetMin().Utf8ToString());
            AssertEquals("bar", terms.GetMax().Utf8ToString());
        }

        w.Dispose();
        directoryReader.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousExitableTerms : ExitableDirectoryReader.ExitableTerms
    {
        public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
        {
            Fail("min and max should be retrieved from block tree, no need to iterate");
            return null;
        }
    }

    private static QueryTimeout InfiniteQueryTimeout()
    {
        return (() => false);
    }

    private class CountingQueryTimeout : QueryTimeout
    {
        private int counter = 0;
        public virtual bool ShouldExit()
        {
            counter++;
            return false;
        }

        public virtual int GetShouldExitCallCount()
        {
            return counter;
        }
    }

    private static QueryTimeout ImmediateQueryTimeout()
    {
        return (() => true);
    }

    public interface DvFactory
    {
        DocValuesIterator Create(LeafReader leaf);
    }

    public virtual void TestDocValues()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        AddDVs(d1, 10);
        writer.AddDocument(d1);
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        AddDVs(d2, 100);
        writer.AddDocument(d2);
        Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
        AddDVs(d3, 1000);
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader;
        Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader;
        foreach (DvFactory dvFactory in DummyArrays.AsList(((r) => r.GetSortedDocValues("sorted")), ((r) => r.GetSortedSetDocValues("sortedset")), ((r) => r.GetSortedNumericDocValues("sortednumeric")), ((r) => r.GetNumericDocValues("numeric")), ((r) => r.GetBinaryDocValues("binary"))))
        {
            directoryReader = DirectoryReader.Open(directory);
            exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, ImmediateQueryTimeout());
            {
                IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
                ExpectThrows(typeof(ExitingReaderException), (() =>
                {
                    LeafReader leaf = reader.Leaves()[0].Reader();
                    DocValuesIterator iter = dvFactory.Create(leaf);
                    Scan(leaf, iter);
                }));
                reader.Dispose();
            }

            directoryReader = DirectoryReader.Open(directory);
            exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
            {
                IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
                LeafReader leaf = reader.Leaves()[0].Reader();
                Scan(leaf, dvFactory.Create(leaf));
                AssertNull(leaf.GetNumericDocValues("absent"));
                AssertNull(leaf.GetBinaryDocValues("absent"));
                AssertNull(leaf.GetSortedDocValues("absent"));
                AssertNull(leaf.GetSortedNumericDocValues("absent"));
                AssertNull(leaf.GetSortedSetDocValues("absent"));
                reader.Dispose();
            }
        }

        directory.Dispose();
    }

    public virtual void TestFloatVectorValues()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int numDoc = AtLeast(20);
        int deletedDoc = AtMost(5);
        int dimension = AtLeast(3);
        for (int i = 0; i < numDoc; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            float[] value = new float[dimension];
            for (int j = 0; j < dimension; j++)
            {
                value[j] = Random().NextFloat();
            }

            FieldType fieldType = KnnFloatVectorField.CreateFieldType(dimension, VectorSimilarityFunction.COSINE);
            doc.Add(new KnnFloatVectorField("vector", value, fieldType));
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Commit();
        for (int i = 0; i < deletedDoc; i++)
        {
            writer.DeleteDocuments(new Term("id", Convert.ToString(i)));
        }

        writer.Dispose();
        QueryTimeout queryTimeout;
        if (Random().NextBoolean())
        {
            queryTimeout = ImmediateQueryTimeout();
        }
        else
        {
            queryTimeout = InfiniteQueryTimeout();
        }

        Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(directory);
        Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader = directoryReader;
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout);
        IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        LeafReaderContext context = reader.Leaves()[0];
        LeafReader leaf = context.Reader();
        if (queryTimeout.ShouldExit())
        {
            ExpectThrows(typeof(ExitingReaderException), (() =>
            {
                KnnVectorValues values = leaf.GetFloatVectorValues("vector");
                ScanAndRetrieve(leaf, values);
            }));
            ExpectThrows(typeof(ExitingReaderException), (() => leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVector(dimension), 5, leaf.GetLiveDocs(), int.MaxValue)));
        }
        else
        {
            KnnVectorValues values = leaf.GetFloatVectorValues("vector");
            ScanAndRetrieve(leaf, values);
            leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVector(dimension), 5, leaf.GetLiveDocs(), int.MaxValue);
        }

        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestByteVectorValues()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int numDoc = AtLeast(20);
        int deletedDoc = AtMost(5);
        int dimension = AtLeast(3);
        for (int i = 0; i < numDoc; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            byte[] value = new byte[dimension];
            Random().NextBytes(value);
            doc.Add(new KnnByteVectorField("vector", value, VectorSimilarityFunction.COSINE));
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Commit();
        for (int i = 0; i < deletedDoc; i++)
        {
            writer.DeleteDocuments(new Term("id", Convert.ToString(i)));
        }

        writer.Dispose();
        QueryTimeout queryTimeout;
        if (Random().NextBoolean())
        {
            queryTimeout = ImmediateQueryTimeout();
        }
        else
        {
            queryTimeout = InfiniteQueryTimeout();
        }

        Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(directory);
        Org.Apache.Lucene.Index.DirectoryReader exitableDirectoryReader = directoryReader;
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout);
        IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        LeafReaderContext context = reader.Leaves()[0];
        LeafReader leaf = context.Reader();
        if (queryTimeout.ShouldExit())
        {
            ExpectThrows(typeof(ExitingReaderException), (() =>
            {
                KnnVectorValues values = leaf.GetByteVectorValues("vector");
                ScanAndRetrieve(leaf, values);
            }));
            ExpectThrows(typeof(ExitingReaderException), (() => leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVectorBytes(dimension), 5, leaf.GetLiveDocs(), int.MaxValue)));
        }
        else
        {
            KnnVectorValues values = leaf.GetByteVectorValues("vector");
            ScanAndRetrieve(leaf, values);
            leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVectorBytes(dimension), 5, leaf.GetLiveDocs(), int.MaxValue);
        }

        reader.Dispose();
        directory.Dispose();
    }

    private static void ScanAndRetrieve(LeafReader leaf, KnnVectorValues values)
    {
        KnnVectorValues.DocIndexIterator iter = values.GetEnumerator();
        for (iter.NextDoc(); iter.DocID() != DocIdSetIterator.NO_MORE_DOCS && iter.DocID() < leaf.MaxDoc();)
        {
            int docId = iter.DocID();
            if (docId >= leaf.MaxDoc())
            {
                break;
            }

            int nextDocId = docId + 1;
            if (Random().NextBoolean() && nextDocId < leaf.MaxDoc())
            {
                iter.Advance(nextDocId);
            }
            else
            {
                iter.NextDoc();
            }

            if (Random().NextBoolean() && iter.DocID() != DocIdSetIterator.NO_MORE_DOCS && values is FloatVectorValues)
            {
                ((FloatVectorValues)(values)).VectorValue(iter.Index());
            }
        }
    }

    private static void Scan(LeafReader leaf, DocValuesIterator iter)
    {
        for (iter.NextDoc(); iter.DocID() != DocIdSetIterator.NO_MORE_DOCS && iter.DocID() < leaf.MaxDoc();)
        {
            int nextDocId = iter.DocID() + 1;
            if (Random().NextBoolean() && nextDocId < leaf.MaxDoc())
            {
                if (Random().NextBoolean())
                {
                    iter.Advance(nextDocId);
                }
                else
                {
                    iter.AdvanceExact(nextDocId);
                }
            }
            else
            {
                iter.NextDoc();
            }
        }
    }

    private void AddDVs(Org.Apache.Lucene.Document.Document d1, int i)
    {
        d1.Add(new NumericDocValuesField("numeric", i));
        d1.Add(new BinaryDocValuesField("binary", new BytesRef("" + i)));
        d1.Add(new SortedDocValuesField("sorted", new BytesRef("" + i)));
        d1.Add(new SortedNumericDocValuesField("sortednumeric", i));
        d1.Add(new SortedSetDocValuesField("sortedset", new BytesRef("" + i)));
    }
}