using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Search;
public class TestBooleanOr : LuceneTestCase
{
    private static readonly string FIELD_T = "T";
    private static readonly string FIELD_C = "C";
    private readonly TermQuery t1 = new TermQuery(new Term(FIELD_T, "files"));
    private readonly TermQuery t2 = new TermQuery(new Term(FIELD_T, "deleting"));
    private readonly TermQuery c1 = new TermQuery(new Term(FIELD_C, "production"));
    private readonly TermQuery c2 = new TermQuery(new Term(FIELD_C, "optimize"));
    private IndexSearcher searcher = null;
    private Lucene.Store.Directory dir;
    private IndexReader reader;
    private long Search(Query q)
    {
        QueryUtils.Check(Random(), q, searcher);
        return searcher.Search(q, 1000).totalHits.value;
    }

    public virtual void TestElements()
    {
        AssertEquals(1, Search(t1));
        AssertEquals(1, Search(t2));
        AssertEquals(1, Search(c1));
        AssertEquals(1, Search(c2));
    }

    /// <summary>
    /// <code>T:files T:deleting C:production C:optimize </code> it works.
    /// </summary>
    public virtual void TestFlat()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new BooleanClause(t1, BooleanClause.Occur.SHOULD));
        q.Add(new BooleanClause(t2, BooleanClause.Occur.SHOULD));
        q.Add(new BooleanClause(c1, BooleanClause.Occur.SHOULD));
        q.Add(new BooleanClause(c2, BooleanClause.Occur.SHOULD));
        AssertEquals(1, Search(q.Build()));
    }

    /// <summary>
    /// <code>(T:files T:deleting) (+C:production +C:optimize)</code> it works.
    /// </summary>
    public virtual void TestParenthesisMust()
    {
        BooleanQuery.Builder q3 = new BooleanQuery.Builder();
        q3.Add(new BooleanClause(t1, BooleanClause.Occur.SHOULD));
        q3.Add(new BooleanClause(t2, BooleanClause.Occur.SHOULD));
        BooleanQuery.Builder q4 = new BooleanQuery.Builder();
        q4.Add(new BooleanClause(c1, BooleanClause.Occur.MUST));
        q4.Add(new BooleanClause(c2, BooleanClause.Occur.MUST));
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(q3.Build(), BooleanClause.Occur.SHOULD);
        q2.Add(q4.Build(), BooleanClause.Occur.SHOULD);
        AssertEquals(1, Search(q2.Build()));
    }

    /// <summary>
    /// <code>(T:files T:deleting) +(C:production C:optimize)</code> not working. results NO HIT.
    /// </summary>
    public virtual void TestParenthesisMust2()
    {
        BooleanQuery.Builder q3 = new BooleanQuery.Builder();
        q3.Add(new BooleanClause(t1, BooleanClause.Occur.SHOULD));
        q3.Add(new BooleanClause(t2, BooleanClause.Occur.SHOULD));
        BooleanQuery.Builder q4 = new BooleanQuery.Builder();
        q4.Add(new BooleanClause(c1, BooleanClause.Occur.SHOULD));
        q4.Add(new BooleanClause(c2, BooleanClause.Occur.SHOULD));
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(q3.Build(), BooleanClause.Occur.SHOULD);
        q2.Add(q4.Build(), BooleanClause.Occur.MUST);
        AssertEquals(1, Search(q2.Build()));
    }

    /// <summary>
    /// <code>(T:files T:deleting) (C:production C:optimize)</code> not working. results NO HIT.
    /// </summary>
    public virtual void TestParenthesisShould()
    {
        BooleanQuery.Builder q3 = new BooleanQuery.Builder();
        q3.Add(new BooleanClause(t1, BooleanClause.Occur.SHOULD));
        q3.Add(new BooleanClause(t2, BooleanClause.Occur.SHOULD));
        BooleanQuery.Builder q4 = new BooleanQuery.Builder();
        q4.Add(new BooleanClause(c1, BooleanClause.Occur.SHOULD));
        q4.Add(new BooleanClause(c2, BooleanClause.Occur.SHOULD));
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(q3.Build(), BooleanClause.Occur.SHOULD);
        q2.Add(q4.Build(), BooleanClause.Occur.SHOULD);
        AssertEquals(1, Search(q2.Build()));
    }

    public override void SetUp()
    {
        base.SetUp();
        //
        dir = NewDirectory();
        //
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        //
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(NewField(FIELD_T, "Optimize not deleting all files", TextField.TYPE_STORED));
        d.Add(NewField(FIELD_C, "Deleted When I run an optimize in our production environment.", TextField.TYPE_STORED));
        //
        writer.AddDocument(d);
        reader = writer.GetReader();
        //
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestBooleanScorerMax()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        int docCount = AtLeast(10000);
        for (int i = 0; i < docCount; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewField("field", "a", TextField.TYPE_NOT_STORED));
            riw.AddDocument(doc);
        }

        riw.ForceMerge(1);
        IndexReader r = riw.GetReader();
        riw.Dispose();
        IndexSearcher s = NewSearcher(r);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        Weight w = s.CreateWeight(s.Rewrite(bq.Build()), ScoreMode.COMPLETE, 1);
        AssertEquals(1, s.GetIndexReader().Leaves().Count);
        BulkScorer scorer = w.BulkScorer(s.GetIndexReader().Leaves()[0]);
        FixedBitSet hits = new FixedBitSet(docCount);
        AtomicInt32 end = new AtomicInt32();
        LeafCollector c = new AnonymousSimpleCollector(end, hits);
        while (end.IntValue() < docCount)
        {
            int min = end.IntValue();
            int inc = TestUtil.NextInt(Random(), 1, 1000);
            int max = end.AddAndGet(inc);
            scorer.Score(c, null, min, max);
        }

        AssertEquals(docCount, hits.Cardinality());
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        public override void Collect(int doc)
        {
            AssertTrue("collected doc=" + doc + " beyond max=" + end, doc < end.IntValue());
            hits.Set(doc);
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }

        private readonly AtomicInt32 end;
        private readonly FixedBitSet hits;
        public AnonymousSimpleCollector(AtomicInt32 end, FixedBitSet hits)
        {
            this.end = end;
            this.hits = hits;
        }
    }

    private static Scorer Scorer(params int[] matches)
    {
        matches = ArrayUtil.GrowExact(matches, matches.Length + 1);
        matches[matches.Length - 1] = DocIdSetIterator.NO_MORE_DOCS;
        DocIdSetIterator it = new IntArrayDocIdSet(matches, matches.Length - 1).GetEnumerator();
        return new AnonymousScorer(it);
    }

    private sealed class AnonymousScorer : Scorer
    {
        public override DocIdSetIterator GetEnumerator()
        {
            return it;
        }

        public override int DocID()
        {
            return it.DocID();
        }

        public override float GetMaxScore(int upTo)
        {
            return float.MaxValue;
        }

        public override float Score()
        {
            return 0;
        }

        private readonly DocIdSetIterator it;
        public AnonymousScorer(DocIdSetIterator it)
        {
            this.it = it;
        }
    }

    // Make sure that BooleanScorer keeps working even if the sub clauses return
    // next matching docs which are less than the actual next match
    public virtual void TestSubScorerNextIsNotMatch()
    {
        IList<Scorer> optionalScorers = DummyArrays.AsList(Scorer(100000, 1000001, 9999999), Scorer(4000, 1000051), Scorer(5000, 100000, 9999998, 9999999));
        Collections.Shuffle(optionalScorers, Random());
        BooleanScorer scorer = new BooleanScorer(optionalScorers, 1, Random().NextBoolean());
        IList<int> matches = new List<int>();
        scorer.Score(new AnonymousLeafCollector(matches), null, 0, DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(DummyArrays.AsList(4000, 5000, 100000, 1000001, 1000051, 9999998, 9999999), matches);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private IList<int> matches;

        public AnonymousLeafCollector(IList<int> matches)
        {
            this.matches = matches;
        }

        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            matches.Add(doc);
        }
    }
}