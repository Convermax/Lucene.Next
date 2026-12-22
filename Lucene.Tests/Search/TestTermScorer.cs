using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
public class TestTermScorer : LuceneTestCase
{
    protected Lucene.Store.Directory directory;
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
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField(FIELD, values[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        indexReader = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        indexSearcher = NewSearcher(indexReader, false);
        indexSearcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void Dispose()
    {
        indexReader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    public virtual void Test()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        AssertThat(indexSearcher.GetTopReaderContext(), InstanceOf(typeof(LeafReaderContext)));
        LeafReaderContext context = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
        BulkScorer ts = weight.BulkScorer(context);
        // we have 2 documents with the term all in them, one document for all the
        // other values
        IList<TestHit> docs = new List<TestHit>();
        ts.Score(new AnonymousSimpleCollector(docs), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertThat(docs, HasSize(2));
        TestHit doc0 = docs[0];
        TestHit doc5 = docs[1];
        // The scores should be the same
        AssertEquals(doc5.score, doc0.score, 0);
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        private int @base = 0;
        private Scorable scorer;
        private IList<TestHit> docs;

        public AnonymousSimpleCollector(IList<TestHit> docs)
        {
            this.docs = docs;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            float score = scorer.Score();
            doc = doc + @base;
            docs.Add(new TestHit(doc, score));
            AssertThat(score, GreaterThan(0F));
            AssertThat(doc, OneOf(0, 5));
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    public virtual void TestNext()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE, 1);
        AssertThat(indexSearcher.GetTopReaderContext(), InstanceOf(typeof(LeafReaderContext)));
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
        AssertThat(indexSearcher.GetTopReaderContext(), InstanceOf(typeof(LeafReaderContext)));
        LeafReaderContext context = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
        Scorer ts = weight.Scorer(context);
        AssertTrue("Didn't skip", ts.GetEnumerator().Advance(3) != DocIdSetIterator.NO_MORE_DOCS);
        // The next doc should be doc 5
        AssertThat(ts.DocID(), EqualTo(5));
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
        if (TEST_ASSERTS_ENABLED)
        {
            ExpectThrows(typeof(InvalidOperationException), (() =>
            {
                weight.Scorer(forbiddenNorms.GetContext()).GetEnumerator().NextDoc();
            }));
        }

        Weight weight2 = indexSearcher.CreateWeight(termQuery, ScoreMode.COMPLETE_NO_SCORES, 1);
        // should not fail this time since norms are not necessary
        weight2.Scorer(forbiddenNorms.GetContext()).GetEnumerator().NextDoc();
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        public AnonymousFilterLeafReader(LeafReader @in) : base(@in)
        {
        }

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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = TEST_NIGHTLY ? AtLeast(128 * 8 * 8 * 3) : AtLeast(500); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                int freq = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(3));
                for (int k = 0; k < freq; ++k)
                {
                    doc.Add(new TextField("foo", Convert.ToString(start + j), Field.Store.NO));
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

    public virtual void TestNextDocsAndScores()
    {
        Term allTerm = new Term(FIELD, "all");
        TermQuery termQuery = new TermQuery(allTerm);
        Weight weight = indexSearcher.CreateWeight(termQuery, ScoreMode.TOP_SCORES, 1F);
        LeafReaderContext context = indexSearcher.GetIndexReader().Leaves()[0];
        Bits liveDocs = context.Reader().GetLiveDocs();
        Scorer scorer1 = weight.Scorer(context);
        Scorer scorer2 = weight.Scorer(context);
        scorer1.GetEnumerator().NextDoc();
        scorer2.GetEnumerator().NextDoc();
        DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
        while (true)
        {
            int curDoc = scorer2.GetEnumerator().DocID();
            int upTo = TestUtil.NextInt(Random(), curDoc, (int)(Math.Min(int.MaxValue, curDoc + 512L)));
            scorer1.NextDocsAndScores(upTo, liveDocs, buffer);
            AssertEquals(buffer.size == 0, curDoc >= upTo);
            for (int i = 0; i < buffer.size; ++i)
            {
                while (liveDocs != null && liveDocs[scorer2.GetEnumerator().DocID()] == false)
                {
                    scorer2.GetEnumerator().NextDoc();
                }

                AssertEquals(scorer2.GetEnumerator().DocID(), buffer.docs[i]);
                AssertEquals(scorer2.Score(), buffer.features[i], 0F);
                scorer2.GetEnumerator().NextDoc();
            }

            AssertEquals(scorer2.GetEnumerator().DocID(), scorer1.GetEnumerator().DocID());
            if (scorer1.GetEnumerator().DocID() == DocIdSetIterator.NO_MORE_DOCS)
            {
                break;
            }
        }

        Scorer scorer3 = weight.Scorer(context);
        scorer3.GetEnumerator().NextDoc();
        scorer3.NextDocsAndScores(DocIdSetIterator.NO_MORE_DOCS, new Bits.MatchNoBits(context.Reader().MaxDoc()), buffer);
        AssertEquals(0, buffer.size);
    }
}