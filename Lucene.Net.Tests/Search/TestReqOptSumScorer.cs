using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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
public class TestReqOptSumScorer : LuceneTestCase
{
    public virtual void TestBasicsMust()
    {
        DoTestBasics(Occur.MUST);
    }

    public virtual void TestBasicsFilter()
    {
        DoTestBasics(Occur.FILTER);
    }

    private void DoTestBasics(Lucene.Search.BooleanClause.Occur reqOccur)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "foo", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "foo", Field.Store.NO));
        doc.Add(new StringField("f", "bar", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "foo", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "bar", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "foo", Field.Store.NO));
        doc.Add(new StringField("f", "bar", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("f", "foo"))), reqOccur).Add(new ConstantScoreQuery(new TermQuery(new Term("f", "bar"))), Occur.SHOULD).Build();
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1);
        LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
        Scorer scorer = weight.Scorer(context);
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.GetEnumerator().NextDoc());
        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ScorerSupplier ss = weight.ScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(MathUtils.NextDown(1F));
        if (reqOccur == Occur.MUST)
        {
            AssertEquals(0, scorer.GetEnumerator().NextDoc());
        }

        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        if (reqOccur == Occur.MUST)
        {
            AssertEquals(2, scorer.GetEnumerator().NextDoc());
        }

        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        if (reqOccur == Occur.MUST)
        {
            AssertEquals(1, scorer.GetEnumerator().NextDoc());
            AssertEquals(4, scorer.GetEnumerator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        ss = weight.ScorerSupplier(context);
        ss.SetTopLevelScoringClause();
        scorer = ss[long.MaxValue];
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        if (reqOccur == Occur.MUST)
        {
            AssertEquals(1, scorer.GetEnumerator().NextDoc());
            AssertEquals(4, scorer.GetEnumerator().NextDoc());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxBlock()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        FieldType ft = new FieldType();
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft.SetTokenized(true);
        ft.Freeze();
        for (int i = 0; i < 1024; i++)
        {
            // create documents with an increasing number of As and one B
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new Lucene.Document.Field("foo", new TermFreqTokenStream("a", i + 1), ft));
            if (Random().NextFloat() < 0.5F)
            {
                doc.Add(new Lucene.Document.Field("foo", new TermFreqTokenStream("b", 1), ft));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new TestSimilarity.SimpleSimilarity());
        // freq == score
        // searcher.setSimilarity(new TestSimilarity.SimpleSimilarity());
        Query reqQ = new TermQuery(new Term("foo", "a"));
        Query optQ = new TermQuery(new Term("foo", "b"));
        Query boolQ = new BooleanQuery.Builder().Add(reqQ, Occur.MUST).Add(optQ, Occur.SHOULD).Build();
        Scorer actual = ReqOptScorer(searcher, reqQ, optQ, true);
        Scorer expected = searcher.CreateWeight(boolQ, ScoreMode.COMPLETE, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
        actual.SetMinCompetitiveScore(MathUtils.NextUp(1));
        // Checks that all blocks are fully visited
        for (int i = 0; i < 1024; i++)
        {
            AssertEquals(i, actual.GetEnumerator().NextDoc());
            AssertEquals(i, expected.GetEnumerator().NextDoc());
            AssertEquals(actual.Score(), expected.Score(), 0);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxScoreSegment()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        foreach (string[] values in DummyArrays.AsList(new string[] { "A" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B" }, new string[] { "A" }, new string[] { "B" }, new string[] { "A", "B" }, new string[] { "B" }))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (string value in values)
            {
                doc.Add(new StringField("foo", value, Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        Query reqQ = new ConstantScoreQuery(new TermQuery(new Term("foo", "A")));
        Query optQ = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
        Scorer scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(6, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        scorer.SetMinCompetitiveScore(MathUtils.NextDown(1F));
        AssertEquals(0, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(1, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(4, scorer.GetEnumerator().NextDoc());
        AssertEquals(1, scorer.Score(), 0);
        AssertEquals(6, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, false);
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(1F));
        AssertEquals(3, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(6, scorer.GetEnumerator().NextDoc());
        AssertEquals(2, scorer.Score(), 0);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        scorer = ReqOptScorer(searcher, reqQ, optQ, true);
        scorer.SetMinCompetitiveScore(MathUtils.NextUp(2F));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.GetEnumerator().NextDoc());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMustRandomFrequentOpt()
    {
        DoTestRandom(Occur.MUST, 0.5);
    }

    public virtual void TestMustRandomRareOpt()
    {
        DoTestRandom(Occur.MUST, 0.05);
    }

    public virtual void TestFilterRandomFrequentOpt()
    {
        DoTestRandom(Occur.FILTER, 0.5);
    }

    public virtual void TestFilterRandomRareOpt()
    {
        DoTestRandom(Occur.FILTER, 0.05);
    }

    private void DoTestRandom(Lucene.Search.BooleanClause.Occur reqOccur, double optFreq)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            int numAs = Random().NextBoolean() ? 0 : 1 + Random().NextInt(5);
            int numBs = Random().NextDouble() < optFreq ? 0 : 1 + Random().NextInt(5);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            for (int j = 0; j < numAs; ++j)
            {
                doc.Add(new StringField("f", "A", Field.Store.NO));
            }

            for (int j = 0; j < numBs; ++j)
            {
                doc.Add(new StringField("f", "B", Field.Store.NO));
            }

            if (Random().NextBoolean())
            {
                doc.Add(new StringField("f", "C", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        Query mustTerm = new TermQuery(new Term("f", "A"));
        Query shouldTerm = new TermQuery(new Term("f", "B"));
        Query query = new BooleanQuery.Builder().Add(mustTerm, reqOccur).Add(shouldTerm, Occur.SHOULD).Build();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, int.MaxValue);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        ScoreDoc[] expected = topDocs.scoreDocs;
        // Also test a filtered query, since it does not compute the score on all
        // matches.
        query = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("f", "C")), Occur.FILTER).Build();
        collectorManager = new TopScoreDocCollectorManager(10, int.MaxValue);
        topDocs = searcher.Search(query, collectorManager);
        ScoreDoc[] expectedFiltered = topDocs.scoreDocs;
        CheckHits.CheckTopScores(Random(), query, searcher);
        {
            Query q = new BooleanQuery.Builder().Add(new RandomApproximationQuery(mustTerm, Random()), reqOccur).Add(shouldTerm, Occur.SHOULD).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            ScoreDoc[] actual = topDocs.scoreDocs;
            CheckHits.CheckEqual(query, expected, actual);
            q = new BooleanQuery.Builder().Add(mustTerm, reqOccur).Add(new RandomApproximationQuery(shouldTerm, Random()), Occur.SHOULD).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            actual = topDocs.scoreDocs;
            CheckHits.CheckEqual(q, expected, actual);
            q = new BooleanQuery.Builder().Add(new RandomApproximationQuery(mustTerm, Random()), reqOccur).Add(new RandomApproximationQuery(shouldTerm, Random()), Occur.SHOULD).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(q, collectorManager);
            actual = topDocs.scoreDocs;
            CheckHits.CheckEqual(q, expected, actual);
        }

        {
            Query nestedQ = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("f", "C")), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), nestedQ, searcher);
            query = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new RandomApproximationQuery(new TermQuery(new Term("f", "C")), Random()), Occur.FILTER).Build();
            collectorManager = new TopScoreDocCollectorManager(10, 1);
            topDocs = searcher.Search(nestedQ, collectorManager);
            ScoreDoc[] actualFiltered = topDocs.scoreDocs;
            CheckHits.CheckEqual(nestedQ, expectedFiltered, actualFiltered);
        }

        {
            query = new BooleanQuery.Builder().Add(query, reqOccur).Add(new TermQuery(new Term("f", "C")), Occur.SHOULD).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
            query = new BooleanQuery.Builder().Add(new TermQuery(new Term("f", "C")), reqOccur).Add(query, Occur.SHOULD).Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
        }

        r.Dispose();
        dir.Dispose();
    }

    private static Scorer ReqOptScorer(IndexSearcher searcher, Query reqQ, Query optQ, bool withBlockScore)
    {
        Scorer reqScorer = searcher.CreateWeight(reqQ, ScoreMode.TOP_SCORES, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
        Scorer optScorer = searcher.CreateWeight(optQ, ScoreMode.TOP_SCORES, 1).Scorer(searcher.GetIndexReader().Leaves()[0]);
        if (withBlockScore)
        {
            return new ReqOptSumScorer(reqScorer, optScorer, ScoreMode.TOP_SCORES);
        }
        else
        {
            return new AnonymousReqOptSumScorer(reqScorer, optScorer, ScoreMode.TOP_SCORES);
        }
    }

    private sealed class AnonymousReqOptSumScorer : ReqOptSumScorer
    {
        public AnonymousReqOptSumScorer(Scorer reqScorer, Scorer optScorer, ScoreMode scoreMode) : base(reqScorer, optScorer, scoreMode)
        {
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }
    }

    private class TermFreqTokenStream : TokenStream
    {
        private readonly string term;
        private readonly int termFreq;
        private readonly CharTermAttribute termAtt;
        private readonly TermFrequencyAttribute termFreqAtt;
        private bool finish;
        public TermFreqTokenStream(string term, int termFreq)
        {
            this.term = term;
            this.termFreq = termFreq;
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            termFreqAtt = AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
       
        }

        public override bool IncrementToken()
        {
            if (finish)
            {
                return false;
            }

            ClearAttributes();
            termAtt.Append(term);
            termFreqAtt.SetTermFrequency(termFreq);
            finish = true;
            return true;
        }

        public override void Reset()
        {
            finish = false;
        }
    }
}