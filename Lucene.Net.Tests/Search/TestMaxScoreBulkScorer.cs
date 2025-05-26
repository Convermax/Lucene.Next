using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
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
public class TestMaxScoreBulkScorer : LuceneTestCase
{
    private class CapMaxScoreWindowAt2048Scorer : FilterScorer
    {
        public CapMaxScoreWindowAt2048Scorer(Scorer @in) : base(@in)
        {
        }

        public override int AdvanceShallow(int target)
        {
            return Math.Min(target | 0x7FF, @in.AdvanceShallow(target));
        }

        public override float GetMaxScore(int upTo)
        {
            return @in.GetMaxScore(upTo);
        }
    }

    private void WriteDocuments(Org.Apache.Lucene.Store.Directory dir)
    {
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
        {
            foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                foreach (string value in values)
                {
                    doc.Add(new StringField("foo", value, Field.Store.NO));
                }

                w.AddDocument(doc);
                for (int i = 1; i < MaxScoreBulkScorer.INNER_WINDOW_SIZE; ++i)
                {
                    w.AddDocument(new Org.Apache.Lucene.Document.Document());
                }
            }

            w.ForceMerge(1);
        }
    }

    public virtual void TestBasicsWithTwoDisjunctionClauses()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer1 = new CapMaxScoreWindowAt2048Scorer(scorer1);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer2 = new CapMaxScoreWindowAt2048Scorer(scorer2);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2));
                scorer.Score(new AnonymousLeafCollector(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private int i;
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            switch (i++)
            {
                case 0:
                    AssertEquals(0, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(4096, doc);
                    AssertEquals(2, scorer.Score(), 0);
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 3:
                    AssertEquals(16384, doc);
                    AssertEquals(1, scorer.Score(), 0);
                    break;
                case 4:
                    AssertEquals(20480, doc);
                    AssertEquals(1, scorer.Score(), 0);
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestBasicsWithTwoDisjunctionClausesAndSkipping()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer1 = new CapMaxScoreWindowAt2048Scorer(scorer1);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer2 = new CapMaxScoreWindowAt2048Scorer(scorer2);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2));
                scorer.Score(new AnonymousLeafCollector1(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        private int i;
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            switch (i++)
            {
                case 0:
                    AssertEquals(0, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(4096, doc);
                    AssertEquals(2, scorer.Score(), 0);
                    // simulate top-2 retrieval
                    scorer.SetMinCompetitiveScore(Math.NextUp(2));
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(Math.NextUp(2 + 1));
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestBasicsWithThreeDisjunctionClauses()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                Query clause3 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3);
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer1 = new CapMaxScoreWindowAt2048Scorer(scorer1);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer2 = new CapMaxScoreWindowAt2048Scorer(scorer2);
                Scorer scorer3 = searcher.CreateWeight(searcher.Rewrite(clause3), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer3 = new CapMaxScoreWindowAt2048Scorer(scorer3);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2, scorer3));
                scorer.Score(new AnonymousLeafCollector2(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector2 : LeafCollector
    {
        private int i;
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            switch (i++)
            {
                case 0:
                    AssertEquals(0, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(4096, doc);
                    AssertEquals(2, scorer.Score(), 0);
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                    break;
                case 3:
                    AssertEquals(16384, doc);
                    AssertEquals(1, scorer.Score(), 0);
                    break;
                case 4:
                    AssertEquals(20480, doc);
                    AssertEquals(1 + 3, scorer.Score(), 0);
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestBasicsWithThreeDisjunctionClausesAndSkipping()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                Query clause3 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "C"))), 3);
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer1 = new CapMaxScoreWindowAt2048Scorer(scorer1);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer2 = new CapMaxScoreWindowAt2048Scorer(scorer2);
                Scorer scorer3 = searcher.CreateWeight(searcher.Rewrite(clause3), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                scorer3 = new CapMaxScoreWindowAt2048Scorer(scorer3);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2, scorer3));
                scorer.Score(new AnonymousLeafCollector3(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector3 : LeafCollector
    {
        private int i;
        private Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            switch (i++)
            {
                case 0:
                    AssertEquals(0, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(4096, doc);
                    AssertEquals(2, scorer.Score(), 0);
                    // simulate top-2 retrieval
                    scorer.SetMinCompetitiveScore(Math.NextUp(2));
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(Math.NextUp(2 + 1));
                    break;
                case 3:
                    AssertEquals(20480, doc);
                    AssertEquals(1 + 3, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(Math.NextUp(1 + 3));
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    private class FakeScorer : Scorer
    {
        internal readonly string toString;
        internal int docID = -1;
        internal int maxScoreUpTo = DocIdSetIterator.NO_MORE_DOCS;
        internal float maxScore = 1F;
        internal int cost = 10;
        protected FakeScorer(string toString)
        {
            this.toString = toString;
        }

        public override int DocID()
        {
            return docID;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            // just so that it exposes the right cost
            return DocIdSetIterator.All(cost);
        }

        public override int AdvanceShallow(int target)
        {
            return maxScoreUpTo;
        }

        public override float GetMaxScore(int upTo)
        {
            return maxScore;
        }

        public override float Score()
        {
            throw new NotSupportedException();
        }

        public override string ToString()
        {
            return toString;
        }
    }

    public virtual void TestDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc1 = new Org.Apache.Lucene.Document.Document();
        doc1.Add(new StringField("field", "foo", Store.NO));
        doc1.Add(new StringField("field", "bar", Store.NO));
        doc1.Add(new StringField("field", "quux", Store.NO));
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Document doc3 = new Org.Apache.Lucene.Document.Document();
        foreach (IndexableField field in doc1)
        {
            doc2.Add(field);
            doc3.Add(field);
        }

        doc1.Add(new StringField("id", "1", Store.NO));
        doc2.Add(new StringField("id", "2", Store.NO));
        doc3.Add(new StringField("id", "3", Store.NO));
        w.AddDocument(doc1);
        w.AddDocument(doc2);
        w.AddDocument(doc3);
        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        Query query = new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("field", "foo"))), 1F), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("field", "bar"))), 1.5F), Occur.SHOULD).Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("field", "quux"))), 0.1F), Occur.SHOULD).Build();
        IndexSearcher searcher = NewSearcher(reader);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1F);
        Bits liveDocs = new AnonymousBits();
        // Test min competitive scores that exercise different execution modes
        foreach (float minCompetitiveScore in new float[]
        {
            0F,
            1F,
            1.2F,
            2F
        }

        )
        {
            BulkScorer scorer = weight.BulkScorer(searcher.GetIndexReader().Leaves()[0]);
            LeafCollector collector = new AnonymousLeafCollector4();
            scorer.Score(collector, liveDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
            collector.Finish();
        }

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return index == 1;
        }

        public int Length()
        {
            return 3;
        }
    }

    private sealed class AnonymousLeafCollector4 : LeafCollector
    {
        internal int i = 0;
        public void SetScorer(Scorable scorer)
        {
            scorer.SetMinCompetitiveScore(minCompetitiveScore);
        }

        public void Collect(int doc)
        {
            AssertEquals(1, doc);
            AssertEquals(0, i++);
        }

        public void Finish()
        {
            AssertEquals(1, i);
        }
    }

    // This test simulates what happens over time for the query `the quick fox` as collection
    // progresses and the minimum competitive score increases.
    public virtual void TestPartition()
    {
        FakeScorer the = new FakeScorer("the");
        the.cost = 9000;
        the.maxScore = 0.1F;
        FakeScorer quick = new FakeScorer("quick");
        quick.cost = 1000;
        quick.maxScore = 1F;
        FakeScorer fox = new FakeScorer("fox");
        fox.cost = 900;
        fox.maxScore = 1.1F;
        MaxScoreBulkScorer scorer = new MaxScoreBulkScorer(10000, DummyArrays.AsList(the, quick, fox));
        the.docID = 4;
        the.maxScoreUpTo = 130;
        quick.docID = 4;
        quick.maxScoreUpTo = 999;
        fox.docID = 10;
        fox.maxScoreUpTo = 1200;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // less than the minimum score of every clause
        scorer.minCompetitiveScore = 0.09F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are still essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // equal to the maximum score of `the`
        scorer.minCompetitiveScore = 0.1F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are still essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // gt than the minimum score of `the`
        scorer.minCompetitiveScore = 0.11F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the is non essential
        AssertEquals(1, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        // equal to the sum of the max scores of the and quick
        scorer.minCompetitiveScore = 1.1F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the is non essential
        AssertEquals(1, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        // greater than the sum of the max scores of the and quick
        scorer.minCompetitiveScore = 1.11F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // fox is required
        AssertEquals(2, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // equal to the sum of the max scores of the and fox
        scorer.minCompetitiveScore = 1.2F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // fox is required
        AssertEquals(2, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // greater than the sum of the max scores of the and fox
        scorer.minCompetitiveScore = 1.21F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // quick and fox are required
        AssertEquals(1, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // equal to the sum of the max scores of quick and fox
        scorer.minCompetitiveScore = 2.1F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // quick and fox are required
        AssertEquals(1, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // greater than the sum of the max scores of quick and fox
        scorer.minCompetitiveScore = 2.11F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // all terms are required
        AssertEquals(0, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // greater than the sum of the max scores of quick and fox
        scorer.minCompetitiveScore = 2.11F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // all terms are required
        AssertEquals(0, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // equal to the sum of the max scores of all terms
        scorer.minCompetitiveScore = 2.2F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the and quick are non essential
        AssertEquals(2, scorer.firstEssentialScorer);
        // all terms are required
        AssertEquals(0, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        AssertSame(quick, scorer.allScorers[1].scorer);
        AssertSame(fox, scorer.allScorers[2].scorer);
        // greater than the sum of the max scores of all terms
        scorer.minCompetitiveScore = 2.21F;
        Collections.Shuffle(Arrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        // no possible match in this window
        AssertFalse(scorer.PartitionScorers());
    }
}