using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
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
public class TestTermScorer : LuceneTestCase
{
    protected Org.Apache.Lucene.Store.Directory directory;
    private static readonly string FIELD = "field";
    protected string[] values = new string[]
    {
        "all",
        "dogs dogs",
        "like",
        "playing",
        "fetch",
        "all"
    };
    protected IndexSearcher indexSearcher;
    protected LeafReader indexReader;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()).SetSimilarity(new ClassicSimilarity()));
        for (int i = 0; i < values.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(FIELD, values[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        indexReader = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        indexSearcher = NewSearcher(indexReader, false);
        indexSearcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void TearDown()
    {
        indexReader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        AssertTrue(indexSearcher.GetTopReaderContext() is LeafReaderContext);
        LeafReaderContext context = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
        BulkScorer ts = weight.BulkScorer(context);
        // we have 2 documents with the term all in them, one document for all the
        // other values
        IList<TestHit> docs = new List();
        ts.Score(new AnonymousSimpleCollector(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue("docs Size: " + docs.Count + " is not: " + 2, docs.Count == 2);
        TestHit doc0 = docs[0];
        TestHit doc5 = docs[1];
        // The scores should be the same
        AssertTrue(doc0.score + " does not equal: " + doc5.score, doc0.score == doc5.score);
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        private int @base = 0;
        private Scorable scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            float score = scorer.Score();
            doc = doc + @base;
            docs.Add(new TestHit(doc, score));
            AssertTrue("score " + score + " is not greater than 0", score > 0);
            AssertTrue("Doc: " + doc + " does not equal 0 or doc does not equal 5", doc == 0 || doc == 5);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }
    }

    public virtual void TestNext()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        AssertTrue(indexSearcher.GetTopReaderContext() is LeafReaderContext);
        LeafReaderContext context = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
        Scorer ts = weight.Scorer(context);
        AssertTrue("next did not return a doc", ts.GetEnumerator().NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue("next did not return a doc", ts.GetEnumerator().NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertTrue("next returned a doc and it should not have", ts.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS);
    }

    public virtual void TestAdvance()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        AssertTrue(indexSearcher.GetTopReaderContext() is LeafReaderContext);
        LeafReaderContext context = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
        Scorer ts = weight.Scorer(context);
        AssertTrue("Didn't skip", ts.GetEnumerator().Advance(3) != DocIdSetIterator.NO_MORE_DOCS);
        // The next doc should be doc 5
        AssertTrue("doc should be number 5", ts.DocID() == 5);
    }

    private class TestHit
    {
        public int doc;
        public float score;
        public TestHit(int doc, float score)
        {
            this.doc = doc;
            this.score = score;
        }

        public override string ToString()
        {
            return "TestHit{" + "doc=" + doc + ", score=" + score + "}";
        }
    }

    public virtual void TestDoesNotLoadNorms()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        LeafReader forbiddenNorms = new AnonymousFilterLeafReader(indexReader);
        // We don't use newSearcher because it sometimes runs checkIndex which loads norms
        IndexSearcher indexSearcher = new IndexSearcher(forbiddenNorms);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            weight.Scorer(forbiddenNorms.GetContext()).GetEnumerator().NextDoc();
        }));
        Weight weight2 = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE_NO_SCORES, 1);
        // should not fail this time since norms are not necessary
        weight2.Scorer(forbiddenNorms.GetContext()).GetEnumerator().NextDoc();
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        public override NumericDocValues GetNormValues(string field)
        {
            Fail("Norms should not be loaded");
            // unreachable
            return null;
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

    public virtual void TestRandomTopDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = TEST_NIGHTLY ? AtLeast(128 * 8 * 8 * 3) : AtLeast(500); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                int freq = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(3));
                for (int k = 0; k < freq; ++k)
                {
                    doc.Add(new TextField("foo", Convert.ToString(start + j), Store.NO));
                }
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        for (int iter = 0; iter < 15; ++iter)
        {
            Query query = new TermQuery(new Term("foo", Convert.ToString(iter)));
            TopScoreDocCollectorManager completeManager = new TopScoreDocCollectorManager(10, int.MaxValue); // COMPLETE
            TopScoreDocCollectorManager topScoresManager = new TopScoreDocCollectorManager(10, 1); // TOP_SCORES
            TopDocs complete = searcher.Search(query, completeManager);
            TopDocs topScores = searcher.Search(query, topScoresManager);
            CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
            int filterTerm = Random().NextInt(15);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            // COMPLETE
            completeManager = new TopScoreDocCollectorManager(10, int.MaxValue);
            // TOP_SCORES
            topScoresManager = new TopScoreDocCollectorManager(10, 1);
            complete = searcher.Search(filteredQuery, completeManager);
            topScores = searcher.Search(filteredQuery, topScoresManager);
            CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }
}