using Lucene.Document;
using static Lucene.Index.ExitableDirectoryReader;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Tests.Index;
using Lucene.Util.Automaton;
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
using static System.RandomizedTest;

using static System.MatcherAssert;
namespace Lucene.Index;
public class TestExitableDirectoryReader : LuceneTestCase
{
    private class TestReader : FilterLeafReader
    {
        private class TestTerms : Lucene.Index.FilterLeafReader.FilterTerms
        {
            internal TestTerms(Terms @in) : base(@in)
            {
            }

            public override Lucene.Index.TermsEnum GetEnumerator()
            {
                return new TestTermsEnum(base.GetEnumerator());
            }
        }

        private class TestTermsEnum : Lucene.Index.FilterLeafReader.FilterTermsEnum
        {
            public TestTermsEnum(Lucene.Index.TermsEnum @in) : base(@in)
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
                catch (System.Threading.ThreadInterruptedException _)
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
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d1 = new Lucene.Document.Document();
        d1.Add(NewTextField("default", "one two", Field.Store.YES));
        writer.AddDocument(d1);
        Lucene.Document.Document d2 = new Lucene.Document.Document();
        d2.Add(NewTextField("default", "one three", Field.Store.YES));
        writer.AddDocument(d2);
        Lucene.Document.Document d3 = new Lucene.Document.Document();
        d3.Add(NewTextField("default", "ones two four", Field.Store.YES));
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Lucene.Index.DirectoryReader directoryReader;
        Lucene.Index.DirectoryReader exitableDirectoryReader;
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
        ExpectThrows<ExitingReaderException>(typeof(ExitingReaderException), (() =>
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
    /// 
    /// <p>TODO: incredibly slow
    /// </summary>
    /// <exception cref = "Exception">on error</exception>
    [Nightly]
    public virtual void TestExitableTermsEnumSampleTimeoutCheck()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random()))))
            {
                for (int i = 0; i < 50; i++)
                {
                    Lucene.Document.Document d1 = new Lucene.Document.Document();
                    d1.Add(NewTextField("default", "term" + i, Field.Store.YES));
                    writer.AddDocument(d1);
                }

                writer.ForceMerge(1);
                writer.Commit();
                Lucene.Index.DirectoryReader directoryReader;
                Lucene.Index.DirectoryReader exitableDirectoryReader;
                IndexReader reader;
                IndexSearcher searcher;
                Query query = new PrefixQuery(new Term("default", "term"));
                // Set a fairly high timeout value (infinite) and expect the query to complete in that time
                // frame.
                // Not checking the validity of the result, but checking the sampling kicks in to reduce the
                // number of timeout check
                CountingQueryTimeout queryTimeout = new CountingQueryTimeout();
                directoryReader = DirectoryReader.Open(directory);
                exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout.ShouldExit);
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
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document d1 = new Lucene.Document.Document();
        d1.Add(new IntPoint("default", 10));
        writer.AddDocument(d1);
        Lucene.Document.Document d2 = new Lucene.Document.Document();
        d2.Add(new IntPoint("default", 100));
        writer.AddDocument(d2);
        Lucene.Document.Document d3 = new Lucene.Document.Document();
        d3.Add(new IntPoint("default", 1000));
        writer.AddDocument(d3);
        writer.ForceMerge(1);
        writer.Commit();
        writer.Dispose();
        Lucene.Index.DirectoryReader directoryReader;
        Lucene.Index.DirectoryReader exitableDirectoryReader;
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
        ExpectThrows<ExitingReaderException>(typeof(ExitingReaderException), (() =>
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

    private sealed class CustomException : Exception
    {
    }

    /// <summary>
    /// A match-nothing leading wildcard scans every term in one next() call; it must be stoppable.
    /// </summary>
    public virtual void TestExitableTermsIntersectChecksTimeoutDuringScan()
    {
        int numTerms = 20_000;
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat()));
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc))
            {
                for (int i = 0; i < numTerms; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("f", String.Format(Locale.ROOT, "{0:D10}", i), Field.Store.NO));
                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
            }

            CompiledAutomaton matchNothing = new CompiledAutomaton(new RegExp(".*q999").ToAutomaton());
            DirectoryReader reader = DirectoryReader.Open(directory);
            if (Random().NextBoolean())
            {
                reader = new AssertingDirectoryReader(reader);
            }

            try
            {
                // Poll 1 is in the ExitableTermsEnum constructor; polls 2 and 3 come from inside next().
                int[] polls = new int[1];
                QueryTimeout exitOnThirdPoll = () => ++polls[0] >= 3;
                Lucene.Index.TermsEnum te = GetOnlyLeafReader(new ExitableDirectoryReader(reader, exitOnThirdPoll)).Terms("f").Intersect(matchNothing, null);
                ExpectThrows<ExitingReaderException>(typeof(ExitingReaderException), () => te.Next());
                AssertEquals(3, polls[0]);

                CountingQueryTimeout neverExit = new CountingQueryTimeout();
                te = GetOnlyLeafReader(new ExitableDirectoryReader(reader, neverExit.ShouldExit)).Terms("f").Intersect(matchNothing, null);
                AssertNull(te.Next());
                AssertTrue("polls=" + neverExit.GetShouldExitCallCount(), neverExit.GetShouldExitCallCount() > numTerms / 1024);

                // A caller can surface its own exception by throwing it from shouldExit().
                QueryTimeout custom = () =>
                {
                    throw new CustomException();
                };
                Lucene.Index.TermsEnum customTe = GetOnlyLeafReader(reader).Terms("f").Intersect(matchNothing, null, custom);
                ExpectThrows<CustomException>(typeof(CustomException), () => customTe.Next());
            }
            finally
            {
                reader.Dispose();
            }
        }
    }

    public virtual void TestExitableTermsMinAndMax()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        StringField fooField = new StringField("foo", "bar", Field.Store.NO);
        doc.Add(fooField);
        w.AddDocument(doc);
        w.Flush();
        Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(w);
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
        public AnonymousExitableTerms(Terms terms, QueryTimeout queryTimeout) : base(terms, queryTimeout)
        {
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            Fail("min and max should be retrieved from block tree, no need to iterate");
            return null;
        }
    }

    private static QueryTimeout InfiniteQueryTimeout()
    {
        return (() => false);
    }

    private class CountingQueryTimeout /*: QueryTimeout*/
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

    public virtual void TestDocValues()
    {
        using (Lucene.Store.Directory directory = NewDirectory())
        {
            Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Lucene.Document.Document d1 = new Lucene.Document.Document();
            AddDVs(d1, 10);
            writer.AddDocument(d1);
            Lucene.Document.Document d2 = new Lucene.Document.Document();
            AddDVs(d2, 100);
            writer.AddDocument(d2);
            Lucene.Document.Document d3 = new Lucene.Document.Document();
            AddDVs(d3, 1000);
            writer.AddDocument(d3);
            writer.ForceMerge(1);
            writer.Commit();
            writer.Dispose();
            Lucene.Index.DirectoryReader directoryReader;
            Lucene.Index.DirectoryReader exitableDirectoryReader;
            foreach (IOFunction<LeafReader, DocValuesIterator> dvFactory in DummyArrays.AsList<IOFunction<LeafReader, DocValuesIterator>>(((r) => r.GetSortedDocValues("sorted")), ((r) => r.GetSortedSetDocValues("sortedset")), ((r) => r.GetSortedNumericDocValues("sortednumeric")), ((r) => r.GetNumericDocValues("numeric")), ((r) => r.GetBinaryDocValues("binary"))))
            {
                directoryReader = DirectoryReader.Open(directory);
                exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, ImmediateQueryTimeout());
                using (IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader)))
                {
                    ExpectThrows(typeof(ExitingReaderException), (() =>
                    {
                        LeafReader leaf = reader.Leaves()[0].Reader();
                        DocValuesIterator iter = dvFactory(leaf);
                        Scan(leaf, iter);
                    }));
                }

                directoryReader = DirectoryReader.Open(directory);
                exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, InfiniteQueryTimeout());
                using (IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader)))
                {
                    LeafReader leaf = reader.Leaves()[0].Reader();
                    Scan(leaf, dvFactory(leaf));
                    AssertNull(leaf.GetNumericDocValues("absent"));
                    AssertNull(leaf.GetBinaryDocValues("absent"));
                    AssertNull(leaf.GetSortedDocValues("absent"));
                    AssertNull(leaf.GetSortedNumericDocValues("absent"));
                    AssertNull(leaf.GetSortedSetDocValues("absent"));
                }
            }

            // Test that singleton docValues stay as singleton docValues after filtering
            directoryReader = DirectoryReader.Open(directory);
            using (IndexReader reader = new TestReader(GetOnlyLeafReader(directoryReader)))
            using (IndexReader exitableReader = new TestReader(GetOnlyLeafReader(new ExitableDirectoryReader(DirectoryReader.Open(directory), InfiniteQueryTimeout()))))
            {
                LeafReader leafReader = reader.Leaves().GetFirst().Reader();
                LeafReader exitableLeafReader = exitableReader.Leaves().GetFirst().Reader();
                if (leafReader.GetSortedSetDocValues("sortedset") is SingletonSortedSetDocValues)
                {
                    AssertThat(exitableLeafReader.GetSortedSetDocValues("sortedset"), Matchers.InstanceOf(typeof(SingletonSortedSetDocValues)));
                }

                if (leafReader.GetSortedNumericDocValues("sortednumeric") is SingletonSortedNumericDocValues)
                {
                    AssertThat(exitableLeafReader.GetSortedNumericDocValues("sortednumeric"), Matchers.InstanceOf(typeof(SingletonSortedNumericDocValues)));
                }
            }
        }
    }

    public virtual void TestFloatVectorValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int numDoc = AtLeast(20);
        int deletedDoc = AtMost(5);
        int dimension = AtLeast(3);
        for (int i = 0; i < numDoc; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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

        Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(directory);
        Lucene.Index.DirectoryReader exitableDirectoryReader = directoryReader;
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout);
        IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        LeafReaderContext context = reader.Leaves()[0];
        LeafReader leaf = context.Reader();
        if (queryTimeout())
        {
            ExpectThrows<ExitingReaderException>(typeof(ExitingReaderException), (() =>
            {
                KnnVectorValues values = leaf.GetFloatVectorValues("vector");
                ScanAndRetrieve(leaf, values);
            }));
            ExpectThrows(typeof(ExitingReaderException), (() => leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVector(dimension), 5, AcceptDocs.FromLiveDocs(leaf.GetLiveDocs(), leaf.MaxDoc()), int.MaxValue)));
        }
        else
        {
            KnnVectorValues values = leaf.GetFloatVectorValues("vector");
            ScanAndRetrieve(leaf, values);
            leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVector(dimension), 5, AcceptDocs.FromLiveDocs(leaf.GetLiveDocs(), leaf.MaxDoc()), int.MaxValue);
        }

        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestByteVectorValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int numDoc = AtLeast(20);
        int deletedDoc = AtMost(5);
        int dimension = AtLeast(3);
        for (int i = 0; i < numDoc; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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

        Lucene.Index.DirectoryReader directoryReader = DirectoryReader.Open(directory);
        Lucene.Index.DirectoryReader exitableDirectoryReader = directoryReader;
        exitableDirectoryReader = new ExitableDirectoryReader(directoryReader, queryTimeout);
        IndexReader reader = new TestReader(GetOnlyLeafReader(exitableDirectoryReader));
        LeafReaderContext context = reader.Leaves()[0];
        LeafReader leaf = context.Reader();
        if (queryTimeout())
        {
            ExpectThrows<ExitingReaderException>(typeof(ExitingReaderException), (() =>
            {
                KnnVectorValues values = leaf.GetByteVectorValues("vector");
                ScanAndRetrieve(leaf, values);
            }));
            ExpectThrows(typeof(ExitingReaderException), (() => leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVectorBytes(dimension), 5, AcceptDocs.FromLiveDocs(leaf.GetLiveDocs(), leaf.MaxDoc()), int.MaxValue)));
        }
        else
        {
            KnnVectorValues values = leaf.GetByteVectorValues("vector");
            ScanAndRetrieve(leaf, values);
            leaf.SearchNearestVectors("vector", TestVectorUtil.RandomVectorBytes(dimension), 5, AcceptDocs.FromLiveDocs(leaf.GetLiveDocs(), leaf.MaxDoc()), int.MaxValue);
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

    private void AddDVs(Lucene.Document.Document d1, int i)
    {
        d1.Add(new NumericDocValuesField("numeric", i));
        d1.Add(new BinaryDocValuesField("binary", new BytesRef("" + i)));
        d1.Add(new SortedDocValuesField("sorted", new BytesRef("" + i)));
        d1.Add(new SortedNumericDocValuesField("sortednumeric", i));
        d1.Add(new SortedSetDocValuesField("sortedset", new BytesRef("" + i)));
    }
}