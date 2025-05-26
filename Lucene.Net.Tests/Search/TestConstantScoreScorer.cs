using static Org.Apache.Lucene.Search.BooleanClause;
using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
public class TestConstantScoreScorer : LuceneTestCase
{
    private static readonly string FIELD = "f";
    private static readonly string[] VALUES = new string[]
    {
        "foo",
        "bar",
        "foo bar",
        "bar foo",
        "foo not bar",
        "bar foo bar",
        "azerty"
    };
    private static readonly Query TERM_QUERY = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "foo")), Occur.MUST).Add(new TermQuery(new Term(FIELD, "bar")), Occur.MUST).Build();
    private static readonly Query PHRASE_QUERY = new PhraseQuery(FIELD, "foo", "bar");
    public virtual void TestMatching_ScoreMode_COMPLETE()
    {
        TestMatching(ScoreMode.COMPLETE);
    }

    public virtual void TestMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestMatching(ScoreMode.COMPLETE_NO_SCORES);
    }

    private void TestMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(TERM_QUERY, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            // "bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(3, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(4, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(TERM_QUERY, 1F, ScoreMode.TOP_SCORES);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE()
    {
        TestTwoPhaseMatching(ScoreMode.COMPLETE);
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestTwoPhaseMatching(ScoreMode.COMPLETE_NO_SCORES);
    }

    private void TestTwoPhaseMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(PHRASE_QUERY, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" will match the approximation but not the two phase iterator
            // "foo bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(PHRASE_QUERY, 1F, ScoreMode.TOP_SCORES);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    internal class TestConstantScoreScorerIndex : IDisposable
    {
        private readonly Org.Apache.Lucene.Store.Directory directory;
        private readonly RandomIndexWriter writer;
        private readonly IndexReader reader;
        internal TestConstantScoreScorerIndex()
        {
            directory = NewDirectory();
            writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy(Random().NextBoolean())));
            foreach (string VALUE in VALUES)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, VALUE, Field.Store.YES));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            reader = writer.GetReader();
            writer.Dispose();
        }

        internal virtual ConstantScoreScorer ConstantScoreScorer(Query query, float score, ScoreMode scoreMode)
        {
            IndexSearcher searcher = NewSearcher(reader);
            Weight weight = searcher.CreateWeight(new ConstantScoreQuery(query), scoreMode, 1);
            IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
            AssertEquals(1, leaves.Count);
            LeafReaderContext context = leaves[0];
            Scorer scorer = weight.Scorer(context);
            if (scorer.TwoPhaseIterator() == null)
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.GetEnumerator());
            }
            else
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.TwoPhaseIterator());
            }
        }

        public virtual void Dispose()
        {
            reader.Dispose();
            directory.Dispose();
        }
    }

    public virtual void TestEarlyTermination()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        int numDocs = 50;
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field f = NewTextField("key", i % 2 == 0 ? "foo bar" : "baz", Field.Store.YES);
            doc.Add(f);
            iw.AddDocument(doc);
        }

        IndexReader ir = DirectoryReader.Open(iw);
        // Don't use threads so that we can assert on the number of visited hits
        IndexSearcher @is = NewSearcher(ir, true, true, false);
        TopScoreDocCollectorManager c = new TopScoreDocCollectorManager(10, 10);
        TopDocs topDocs = @is.Search(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), c);
        AssertEquals(11, topDocs.totalHits.Value());
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
        c = new TopScoreDocCollectorManager(10, 10);
        Query query = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("key", "bar"))), Occur.FILTER).Build();
        topDocs = @is.Search(query, c);
        AssertEquals(11, topDocs.totalHits.Value());
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }
}