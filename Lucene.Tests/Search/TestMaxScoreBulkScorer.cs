using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestMaxScoreBulkScorer : LuceneTestCase
{
    private void WriteDocuments(Lucene.Store.Directory dir)
    {
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
        {
            foreach (string[] values in DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" }))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                foreach (string value in values)
                {
                    doc.Add(new StringField("foo", value, Field.Store.NO));
                }

                w.AddDocument(doc);
                for (int i = 1; i < MaxScoreBulkScorer.INNER_WINDOW_SIZE; ++i)
                {
                    w.AddDocument(new Lucene.Document.Document());
                }
            }

            w.ForceMerge(1);
        }
    }

    public virtual void TestBasicsWithTwoDisjunctionClauses()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), null);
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

    public virtual void TestFilteredDisjunction()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "C")));
                Query filter = new TermQuery(new Term("foo", "B"));
                if (Random().NextBoolean())
                {
                    clause1 = new RandomApproximationQuery(clause1, Random());
                    clause2 = new RandomApproximationQuery(clause2, Random());
                }

                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer filterScorer = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), filterScorer);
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
                    AssertEquals(2, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 2:
                    AssertEquals(20480, doc);
                    AssertEquals(1, scorer.Score(), 0);
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestFilteredDisjunctionWithSkipping()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "C")));
                Query filter = new TermQuery(new Term("foo", "B"));
                if (Random().NextBoolean())
                {
                    clause1 = new RandomApproximationQuery(clause1, Random());
                    clause2 = new RandomApproximationQuery(clause2, Random());
                }

                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer filterScorer = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), filterScorer);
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
                    AssertEquals(2, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2));
                    break;
                case 1:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2 + 1));
                    break;
                default:
                    DummySystem.@out.Println(i);
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestBasicsWithTwoDisjunctionClausesAndSkipping()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            WriteDocuments(dir);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), null);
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
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2));
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2 + 1));
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    public virtual void TestBasicsWithThreeDisjunctionClauses()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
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
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer3 = searcher.CreateWeight(searcher.Rewrite(clause3), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2, scorer3), null);
                scorer.Score(new AnonymousLeafCollector4(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector4 : LeafCollector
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
        using (Lucene.Store.Directory dir = NewDirectory())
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
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer3 = searcher.CreateWeight(searcher.Rewrite(clause3), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2, scorer3), null);
                scorer.Score(new AnonymousLeafCollector5(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector5 : LeafCollector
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
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2));
                    break;
                case 2:
                    AssertEquals(12288, doc);
                    AssertEquals(2 + 1 + 3, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(2 + 1));
                    break;
                case 3:
                    AssertEquals(20480, doc);
                    AssertEquals(1 + 3, scorer.Score(), 0);
                    scorer.SetMinCompetitiveScore(MathUtils.NextUp(1 + 3));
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
        public FakeScorer(string toString)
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(new StringField("field", "foo", Field.Store.NO));
        doc1.Add(new StringField("field", "bar", Field.Store.NO));
        doc1.Add(new StringField("field", "quux", Field.Store.NO));
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        Lucene.Document.Document doc3 = new Lucene.Document.Document();
        foreach (IndexableField field in doc1)
        {
            doc2.Add(field);
            doc3.Add(field);
        }

        doc1.Add(new StringField("id", "1", Field.Store.NO));
        doc2.Add(new StringField("id", "2", Field.Store.NO));
        doc3.Add(new StringField("id", "3", Field.Store.NO));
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
            LeafCollector collector = new AnonymousLeafCollector6(minCompetitiveScore);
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

    private sealed class AnonymousLeafCollector6 : LeafCollector
    {
        internal int i = 0;
        private float minCompetitiveScore;

        public AnonymousLeafCollector6(float minCompetitiveScore)
        {
            this.minCompetitiveScore = minCompetitiveScore;
        }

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

    /// <summary>
    /// Test that the bitset-based filter path in MaxScoreBulkScorer is exercised when the filter is
    /// dense enough. This creates a filter whose cost exceeds maxDoc/32 (the density threshold) so
    /// that filterMatches is non-null and fillScoreBufferViaBitSet is used.
    /// </summary>
    public virtual void TestFilteredDisjunctionWithDenseFilter()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            // We need maxDoc >= INNER_WINDOW_SIZE (4096) and filter.cost >= maxDoc/32.
            // Create INNER_WINDOW_SIZE + 1 docs. Add the filter term "F" to all of them,
            // and scoring terms "A" and "C" to specific docs.
            int numDocs = MaxScoreBulkScorer.INNER_WINDOW_SIZE + 1;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // Dense filter: every doc matches
                    doc.Add(new StringField("foo", "F", Field.Store.NO));
                    if (i == 0 || i == 1)
                    {
                        doc.Add(new StringField("foo", "A", Field.Store.NO));
                    }

                    if (i == 1 || i == 2)
                    {
                        doc.Add(new StringField("foo", "C", Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "C")));
                Query filter = new TermQuery(new Term("foo", "F"));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                // Verify the filter is dense enough to trigger the bitset path
                Scorer filterCheck = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                AssertTrue("filter should be dense enough for bitset path", filterCheck.GetEnumerator().Cost() >= context.Reader().MaxDoc() / DenseConjunctionBulkScorer.DENSITY_THRESHOLD_INVERSE);
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer filterScorer = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer scorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), filterScorer);
                // Doc 0: has A (score=2), filter matches
                // Doc 1: has A+C (score=2+1=3), filter matches
                // Doc 2: has C (score=1), filter matches
                scorer.Score(new AnonymousLeafCollector7(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousLeafCollector7 : LeafCollector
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
                    AssertEquals(2, scorer.Score(), 0);
                    break;
                case 1:
                    AssertEquals(1, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                case 2:
                    AssertEquals(2, doc);
                    AssertEquals(1, scorer.Score(), 0);
                    break;
                default:
                    Fail();
                    break;
            }
        }
    }

    /// <summary>
    /// Test the bitset-based filter path with acceptDocs (live docs) to verify that deleted docs are
    /// correctly excluded when the filter is loaded into a bitset.
    /// </summary>
    public virtual void TestFilteredDisjunctionWithDenseFilterAndAcceptDocs()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = MaxScoreBulkScorer.INNER_WINDOW_SIZE + 1;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("foo", "F", Field.Store.NO));
                    if (i == 0 || i == 1 || i == 2)
                    {
                        doc.Add(new StringField("foo", "A", Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query filter = new TermQuery(new Term("foo", "F"));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                // Need at least 2 scoring clauses for MaxScoreBulkScorer
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "A")));
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer filterScorer = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer bulkScorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), filterScorer);
                // acceptDocs that excludes doc 1
                Bits acceptDocs = new AnonymousBits1(numDocs);
                bulkScorer.Score(new AnonymousLeafCollector8(), acceptDocs, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }
    }

    private sealed class AnonymousBits1 : Bits
    {
        public bool Get(int index)
        {
            return index != 1;
        }

        public int Length()
        {
            return numDocs;
        }

        private readonly int numDocs;
        public AnonymousBits1(int numDocs)
        {
            this.numDocs = numDocs;
        }
    }

    private sealed class AnonymousLeafCollector8 : LeafCollector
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
                    // doc 1 skipped by acceptDocs
                    AssertEquals(2, doc);
                    AssertEquals(2 + 1, scorer.Score(), 0);
                    break;
                default:
                    Fail();
                    break;
            }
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
        MaxScoreBulkScorer scorer = new MaxScoreBulkScorer(10000, DummyArrays.AsList<Scorer>(the, quick, fox), null);
        the.docID = 4;
        the.maxScoreUpTo = 130;
        quick.docID = 4;
        quick.maxScoreUpTo = 999;
        fox.docID = 10;
        fox.maxScoreUpTo = 1200;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // less than the minimum score of every clause
        scorer.scorable.minCompetitiveScore = 0.09F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are still essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // equal to the maximum score of `the`
        scorer.scorable.minCompetitiveScore = 0.1F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // all clauses are still essential
        AssertEquals(0, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        // gt than the minimum score of `the`
        scorer.scorable.minCompetitiveScore = 0.11F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the is non essential
        AssertEquals(1, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        // equal to the sum of the max scores of the and quick
        scorer.scorable.minCompetitiveScore = 1.1F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        AssertTrue(scorer.PartitionScorers());
        // the is non essential
        AssertEquals(1, scorer.firstEssentialScorer);
        // no required clauses
        AssertEquals(3, scorer.firstRequiredScorer);
        AssertSame(the, scorer.allScorers[0].scorer);
        // greater than the sum of the max scores of the and quick
        scorer.scorable.minCompetitiveScore = 1.11F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 1.2F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 1.21F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 2.1F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 2.11F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 2.11F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 2.2F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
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
        scorer.scorable.minCompetitiveScore = 2.21F;
        Collections.Shuffle(DummyArrays.AsList(scorer.allScorers), Random());
        scorer.UpdateMaxWindowScores(4, 100);
        // no possible match in this window
        AssertFalse(scorer.PartitionScorers());
    }

    /// <summary>
    /// Test that fillScoreBufferViaBitSet doesn't produce a negative innerWindowSize when the filter
    /// iterator gets advanced past the outer window max, causing essentials to advance past max on the
    /// next inner window iteration.
    /// </summary>
    public virtual void TestFilteredDisjunctionWithFilterGapCausingNegativeWindowSize()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            // Need 2 * INNER_WINDOW_SIZE docs so there's room for a second inner window.
            // Filter only matches first INNER_WINDOW_SIZE docs, creating a gap.
            int numDocs = 2 * MaxScoreBulkScorer.INNER_WINDOW_SIZE;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (i < MaxScoreBulkScorer.INNER_WINDOW_SIZE)
                    {
                        // Dense filter: matches only in the first window
                        doc.Add(new StringField("filter", "F", Field.Store.NO));
                    }

                    if (i == 0)
                    {
                        doc.Add(new StringField("foo", "A", Field.Store.NO));
                        doc.Add(new StringField("foo", "B", Field.Store.NO));
                    }

                    // Place a scoring match beyond the filter range but within outerWindowMax
                    if (i == MaxScoreBulkScorer.INNER_WINDOW_SIZE + 4)
                    {
                        doc.Add(new StringField("foo", "A", Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query clause1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2);
                Query clause2 = new ConstantScoreQuery(new TermQuery(new Term("foo", "B")));
                Query filter = new TermQuery(new Term("filter", "F"));
                LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
                // Verify filter is dense enough for bitset path
                Scorer filterCheck = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                AssertTrue("filter should be dense enough for bitset path", filterCheck.GetEnumerator().Cost() >= context.Reader().MaxDoc() / DenseConjunctionBulkScorer.DENSITY_THRESHOLD_INVERSE);
                Scorer scorer1 = searcher.CreateWeight(searcher.Rewrite(clause1), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer scorer2 = searcher.CreateWeight(searcher.Rewrite(clause2), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                Scorer filterScorer = searcher.CreateWeight(searcher.Rewrite(filter), ScoreMode.TOP_SCORES, 1F).Scorer(context);
                BulkScorer bulkScorer = new MaxScoreBulkScorer(context.Reader().MaxDoc(), DummyArrays.AsList(scorer1, scorer2), filterScorer);
                // Score with a max that allows a second inner window.
                // After the first window, filter.doc = NO_MORE_DOCS (no filter matches >= 4096).
                // Essential queue top is at INNER_WINDOW_SIZE + 4 (< max), triggering the bug
                // in scoreInnerWindowWithFilter where the while loop advances essentials past max.
                bulkScorer.Score(new AnonymousLeafCollector9(), null, 0, numDocs);
            }
        }
    }

    private sealed class AnonymousLeafCollector9 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            // Doc 0 is the only doc matching both filter and scoring clauses
            AssertEquals(0, doc);
        }
    }

    /// <summary>
    /// When the filter is sparse relative to the scorers, MaxScoreBulkScorer should use the leap-frog
    /// path (calling advance() on the filter) rather than the bitset path (calling intoBitSet()). This
    /// simulates a FilteredOrHighMed scenario: one dense scorer + one scorer sparser than the filter.
    /// </summary>
    public virtual void TestSparseFilterUsesLeapFrog()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        for (int i = 0; i < 10000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("body", "high", Field.Store.NO));
            if (i % 50 == 0)
            {
                doc.Add(new TextField("body", "medium", Field.Store.NO));
            }

            if (i % 20 == 0)
            {
                doc.Add(new TextField("filter", "yes", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.Dispose();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        // minScorerCost = min(10000, 200) = 200 < filter.cost(500) → leap-frog
        int[] intoBitSetCalls = new[]
        {
            0
        };
        int[] advanceCalls = new[]
        {
            0
        };
        Query filterQuery = new CountingFilterQuery(new TermQuery(new Term("filter", "yes")), intoBitSetCalls, null, advanceCalls);
        BooleanQuery innerOr = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "high")), Occur.SHOULD).Add(new TermQuery(new Term("body", "medium")), Occur.SHOULD).Build();
        BooleanQuery outerQuery = new BooleanQuery.Builder().Add(innerOr, Occur.MUST).Add(filterQuery, Occur.FILTER).Build();
        Query rewritten = searcher.Rewrite(outerQuery);
        Weight weight = searcher.CreateWeight(rewritten, ScoreMode.TOP_SCORES, 1F);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            ScorerSupplier ss = weight.ScorerSupplier(ctx);
            if (ss != null)
            {
                BulkScorer bs = ss.BulkScorer();
                AssertTrue("Expected MaxScoreBulkScorer but got " + bs.GetType().GetSimpleName(), bs is MaxScoreBulkScorer);
                bs.Score(new AnonymousLeafCollector10(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        AssertTrue("Expected advance() calls (leap-frog) but got intoBitSet=" + intoBitSetCalls[0] + " advance=" + advanceCalls[0], advanceCalls[0] > 0);
        AssertEquals("Expected no intoBitSet() calls for sparse filter", 0, intoBitSetCalls[0]);
        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLeafCollector10 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
        }
    }

    /// <summary>
    /// When all scorers are individually denser than the filter, MaxScoreBulkScorer should use the
    /// bitset path (calling intoBitSet() on the filter). This simulates a FilteredOrHighHigh scenario:
    /// both scorers have higher cost than the filter.
    /// </summary>
    public virtual void TestDenseScorersUseBitSet()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        for (int i = 0; i < 10000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            if (i % 2 == 0)
            {
                doc.Add(new TextField("body", "dense1", Field.Store.NO));
            }

            if (i % 2 == 1)
            {
                doc.Add(new TextField("body", "dense2", Field.Store.NO));
            }

            if (i % 20 == 1)
            {
                doc.Add(new TextField("filter", "yes", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.Commit();

        // Test without-delete paths
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(10000, reader.NumDocs());
        AssertDenseScorersUseBitSet(reader, 500);

        // Test with-delete paths
        w.DeleteDocuments( /* first window */ new Term("id", "20"), new Term("id", "21"), /* another window */ new Term("id", "4101"), new Term("id", "4102"));
        w.Commit();
        DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
        reader.Dispose();
        AssertEquals(9996, newReader.NumDocs());
        AssertDenseScorersUseBitSet(newReader, 498);
        newReader.Dispose();

        w.Dispose();
        dir.Dispose();
    }

    private void AssertDenseScorersUseBitSet(DirectoryReader reader, int expectedCollectedDocs)
    {
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);
        // minScorerCost = min(5000, 5000) = 5000 >= filter.cost(500) → bitset path
        int[] intoBitSetCalls = new[]
        {
            0
        };
        int[] advanceCalls = new[]
        {
            0
        };
        int[] scoredDocs = new int[] { 0 };

        Query filterQuery = new CountingFilterQuery(new TermQuery(new Term("filter", "yes")), intoBitSetCalls, null, advanceCalls);
        BooleanQuery innerOr = new BooleanQuery.Builder().Add(new CountingScorerQuery(new TermQuery(new Term("body", "dense1")), new int[] { int.MaxValue }, new int[] { int.MaxValue }, scoredDocs), Occur.SHOULD).Add(new CountingScorerQuery(new TermQuery(new Term("body", "dense2")), new int[] { int.MaxValue }, new int[] { int.MaxValue }, scoredDocs), Occur.SHOULD).Build();
        BooleanQuery outerQuery = new BooleanQuery.Builder().Add(innerOr, Occur.MUST).Add(filterQuery, Occur.FILTER).Build();
        Query rewritten = searcher.Rewrite(outerQuery);
        Weight weight = searcher.CreateWeight(rewritten, ScoreMode.TOP_SCORES, 1F);
        int[] collectedDocs = new int[] { 0 };
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            ScorerSupplier ss = weight.ScorerSupplier(ctx);
            if (ss != null)
            {
                BulkScorer bs = ss.BulkScorer();
                AssertTrue("Expected MaxScoreBulkScorer but got " + bs.GetType().GetSimpleName(), bs is MaxScoreBulkScorer);
                bs.Score(new AnonymousLeafCollector11(collectedDocs), ctx.Reader().GetLiveDocs(), 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        AssertTrue("Expected intoBitSet() calls (bitset path) but got intoBitSet=" + intoBitSetCalls[0] + " advance=" + advanceCalls[0], intoBitSetCalls[0] > 0);
        AssertEquals(expectedCollectedDocs, collectedDocs[0]);
        AssertEquals(collectedDocs[0], scoredDocs[0]);
    }

    private sealed class AnonymousLeafCollector11 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            AssertEquals(1, doc % 20);
            collectedDocs[0]++;
        }

        private readonly int[] collectedDocs;
        public AnonymousLeafCollector11(int[] collectedDocs)
        {
            this.collectedDocs = collectedDocs;
        }
    }

    /// <summary>
    /// A query wrapper that counts intoBitSet() and advance() calls on the filter iterator. This lets
    /// us detect which path MaxScoreBulkScorer takes without exposing internal state.
    /// </summary>
    private class CountingFilterQuery : Query
    {
        private readonly Query @delegate;
        private readonly int[] intoBitSetCalls;
        private readonly int[] twoPhaseIntoBitSetCalls;
        private readonly int[] advanceCalls;
        internal CountingFilterQuery(Query @delegate, int[] intoBitSetCalls, int[] twoPhaseIntoBitSetCalls, int[] advanceCalls)
        {
            this.@delegate = @delegate;
            this.intoBitSetCalls = intoBitSetCalls;
            this.twoPhaseIntoBitSetCalls = twoPhaseIntoBitSetCalls;
            this.advanceCalls = advanceCalls;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight inner = @delegate.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(this, inner, scoreMode);
        }

        private sealed class AnonymousFilterDocIdSetIterator : FilterDocIdSetIterator
        {
            public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
            {
                this.pclass.intoBitSetCalls[0]++;
                @in.IntoBitSet(upTo, bitSet, offset);
            }

            public override int Advance(int target)
            {
                this.pclass.advanceCalls[0]++;
                return @in.Advance(target);
            }

            public override int NextDoc()
            {
                return @in.NextDoc();
            }

            public override int DocID()
            {
                return @in.DocID();
            }

            private readonly Lucene.Search.DocIdSetIterator innerIter;
            private readonly AnonymousScorerSupplier pclass;
            public AnonymousFilterDocIdSetIterator(Lucene.Search.DocIdSetIterator innerIter, AnonymousScorerSupplier pclass) : base(innerIter)
            {
                this.innerIter = innerIter;
                this.pclass = pclass;
            }
        }

        private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
        {
            private readonly TwoPhaseIterator innerTwoPhase;
            private readonly AnonymousScorerSupplier pclass;
            public AnonymousTwoPhaseIterator(TwoPhaseIterator innerTwoPhase, AnonymousScorerSupplier pclass) : base(innerTwoPhase.Approximation())
            {
                this.innerTwoPhase = innerTwoPhase;
                this.pclass = pclass;
            }

            public override bool Matches()
            {
                return innerTwoPhase.Matches();
            }

            public override float MatchCost()
            {
                return innerTwoPhase.MatchCost();
            }

            public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
            {
                this.pclass.twoPhaseIntoBitSetCalls[0]++;
                innerTwoPhase.IntoBitSet(upTo, bitSet, offset);
            }
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                Scorer innerScorer = innerSS[leadCost];
                TwoPhaseIterator innerTwoPhase = innerScorer.TwoPhaseIterator();
                if (innerTwoPhase != null)
                {
                    TwoPhaseIterator countingTwoPhase = new AnonymousTwoPhaseIterator(innerTwoPhase, this);
                    return new ConstantScoreScorer(0F, scoreMode, countingTwoPhase);
                }

                DocIdSetIterator innerIter = innerScorer.GetEnumerator();
                DocIdSetIterator countingIter = new AnonymousFilterDocIdSetIterator(innerIter, this);
                return new ConstantScoreScorer(0F, scoreMode, countingIter);
            }

            public override long Cost()
            {
                return innerSS.Cost();
            }

            private readonly ScorerSupplier innerSS;
            internal readonly int[] intoBitSetCalls;
            internal readonly int[] twoPhaseIntoBitSetCalls;
            internal readonly int[] advanceCalls;
            private readonly ScoreMode scoreMode;
            public AnonymousScorerSupplier(ScorerSupplier innerSS, int[] intoBitSetCalls, int[] twoPhaseIntoBitSetCalls, int[] advanceCalls, ScoreMode scoreMode)
            {
                this.innerSS = innerSS;
                this.intoBitSetCalls = intoBitSetCalls;
                this.twoPhaseIntoBitSetCalls = twoPhaseIntoBitSetCalls;
                this.advanceCalls = advanceCalls;
                this.scoreMode = scoreMode;
            }
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                ScorerSupplier innerSS = inner.ScorerSupplier(context);
                if (innerSS == null)
                    return null;
                return new AnonymousScorerSupplier(innerSS, query.intoBitSetCalls, query.twoPhaseIntoBitSetCalls, query.advanceCalls, scoreMode);
            }

            private readonly CountingFilterQuery query;
            private readonly Lucene.Search.Weight inner;
            private readonly ScoreMode scoreMode;
            public AnonymousFilterWeight(CountingFilterQuery query, Lucene.Search.Weight inner, ScoreMode scoreMode) : base(query, inner)
            {
                this.query = query;
                this.inner = inner;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
            @delegate.Visit(visitor);
        }

        public override string ToString(string field)
        {
            return "CountingFilter(" + @delegate.ToString(field) + ")";
        }

        public override bool Equals(Query obj)
        {
            return obj is CountingFilterQuery cfq && @delegate.Equals(cfq.@delegate);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + @delegate.GetHashCode();
        }
    }

    /// <summary>
    /// If the filter has no matches for a long prefix of the doc ID space (e.g. because the filtered
    /// field correlates with the index sort), {@link MaxScoreBulkScorer} should consult the filter's
    /// position before computing outer-window score bounds, so that it never spends time computing
    /// bounds over the empty prefix. Concretely: the very first window for which bounds are computed
    /// should already start at or after the filter's first match, rather than at the requested {@code
    /// min}.
    /// </summary>
    public virtual void TestFilterGapSkipsBoundsComputationForEmptyPrefix()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = 1000;
        int filterStart = numDocs - 100; // filter only matches the last 100 docs
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("body", "dense1", Field.Store.NO));
            doc.Add(new TextField("body", "dense2", Field.Store.NO));
            if (i >= filterStart)
            {
                doc.Add(new StringField("filter", "yes", Field.Store.NO));
            }

            w.AddDocument(doc);
        }

        w.Dispose();

        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);

        // Smallest `target`/`upTo` ever passed to advanceShallow()/getMaxScore() on an essential
        // scorer. Once the fix is in place this should never be smaller than filterStart, since bounds
        // should never be computed for the empty prefix before the filter's first match.
        int[] minAdvanceShallowTarget = new[] { int.MaxValue };
        int[] minGetMaxScoreUpTo = new[] { int.MaxValue };

        Query dense1 = new CountingScorerQuery(new TermQuery(new Term("body", "dense1")), minAdvanceShallowTarget, minGetMaxScoreUpTo, new int[1]);
        Query dense2 = new TermQuery(new Term("body", "dense2"));

        BooleanQuery innerOr = new BooleanQuery.Builder().Add(dense1, BooleanClause.Occur.SHOULD).Add(dense2, BooleanClause.Occur.SHOULD).Build();

        Query filter = new TermQuery(new Term("filter", "yes"));

        BooleanQuery outerQuery = new BooleanQuery.Builder().Add(innerOr, BooleanClause.Occur.MUST).Add(filter, BooleanClause.Occur.FILTER).Build();

        Query rewritten = searcher.Rewrite(outerQuery);
        Weight weight = searcher.CreateWeight(rewritten, ScoreMode.TOP_SCORES, 1F);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            ScorerSupplier ss = weight.ScorerSupplier(ctx);
            if (ss != null)
            {
                BulkScorer bs = ss.BulkScorer();
                AssertTrue("Expected MaxScoreBulkScorer but got " + bs.GetType().GetSimpleName(), bs is MaxScoreBulkScorer);
                bs.Score(new AnonymousLeafCollector12(), null, 0, DocIdSetIterator.NO_MORE_DOCS);
            }
        }

        int minTarget = Math.Min(minAdvanceShallowTarget[0], minGetMaxScoreUpTo[0]);
        AssertTrue("Expected advanceShallow()/getMaxScore() to never be called with a target before the " + "filter's first match (" + filterStart + "), but saw target " + minTarget, minTarget >= filterStart);

        reader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLeafCollector12() : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
        }
    }

    public virtual void TestTwoPhaseFilterUsesBitSet()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        for (int i = 0; i < 10000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("body", "dense1", Field.Store.NO));
            doc.Add(new TextField("body", "dense2", Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("filter", i % 20));
            w.AddDocument(doc);
        }

        w.Dispose();

        DirectoryReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = new IndexSearcher(reader);
        searcher.SetQueryCache(null);

        BooleanQuery innerOr = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "dense1")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("body", "dense2")), BooleanClause.Occur.SHOULD).Build();

        int[] twoPhaseIntoBitSetCalls = new int[] { 0 };
        Query delegateFilterQuery = SortedNumericDocValuesField.NewSlowRangeQuery("filter", 1, 1);
        Query filterQuery = new CountingFilterQuery(delegateFilterQuery, null, twoPhaseIntoBitSetCalls, new int[1]);
        BooleanQuery outerQuery = new BooleanQuery.Builder().Add(innerOr, BooleanClause.Occur.MUST).Add(filterQuery, BooleanClause.Occur.FILTER).Build();
        TopDocs topDocs = searcher.Search(outerQuery, 1000);
        AssertEquals(500, topDocs.totalHits.value);
        AssertTrue("Expected twoPhaseIntoBitSetCalls() to be called on the two-phase filter", twoPhaseIntoBitSetCalls[0] > 0);
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// A query wrapper that counts the smallest target/upTo ever passed to advanceShallow()/
    /// getMaxScore() on its scorer. This lets us detect whether MaxScoreBulkScorer computed score
    /// bounds for doc IDs before a given point, without exposing internal state.
    /// </summary>
    private class CountingScorerQuery : Query
    {
        private readonly Query @delegate;
        private readonly int[] minAdvanceShallowTarget;
        private readonly int[] minGetMaxScoreUpTo;
        private readonly int[] scoredDocs;

        internal CountingScorerQuery(Query @delegate, int[] minAdvanceShallowTarget, int[] minGetMaxScoreUpTo, int[] scoredDocs)
        {
            this.@delegate = @delegate;
            this.minAdvanceShallowTarget = minAdvanceShallowTarget;
            this.minGetMaxScoreUpTo = minGetMaxScoreUpTo;
            this.scoredDocs = scoredDocs;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight inner = @delegate.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight1(this, inner);
        }

        private sealed class AnonymousFilterWeight1(CountingScorerQuery pclass, Weight inner) : FilterWeight(pclass, inner)
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                ScorerSupplier innerSS = inner.ScorerSupplier(context);
                if (innerSS == null)
                    return null;
                return new AnonymousScorerSupplier1(innerSS, pclass);
            }

            private sealed class AnonymousScorerSupplier1(ScorerSupplier innerSS, CountingScorerQuery pclass) : ScorerSupplier
            {
                public override Scorer Get(long leadCost)
                {
                    Scorer innerScorer = innerSS.Get(leadCost);
                    return new AnonymousFilterScorer(pclass, innerScorer);
                }

                private sealed class AnonymousFilterScorer(CountingScorerQuery pclass, Scorer innerScorer) : FilterScorer(innerScorer)
                {
                    public override int AdvanceShallow(int target)
                    {
                        pclass.minAdvanceShallowTarget[0] = Math.Min(pclass.minAdvanceShallowTarget[0], target);
                        return @in.AdvanceShallow(target);
                    }

                    public override float GetMaxScore(int upTo)
                    {
                        pclass.minGetMaxScoreUpTo[0] = Math.Min(pclass.minGetMaxScoreUpTo[0], upTo);
                        return @in.GetMaxScore(upTo);
                    }

                    public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
                    {
                        @in.NextDocsAndScores(upTo, liveDocs, buffer);
                        pclass.scoredDocs[0] += buffer.size;
                    }
                }

                public override long Cost()
                {
                    return innerSS.Cost();
                }
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
            @delegate.Visit(visitor);
        }

        public override string ToString(string field)
        {
            return "CountingScorer(" + @delegate.ToString(field) + ")";
        }

        public override bool Equals(Query obj)
        {
            return obj is CountingScorerQuery csq && @delegate.Equals(csq.@delegate);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + @delegate.GetHashCode();
        }
    }
}