using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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
public class TestConstantScoreQuery : LuceneTestCase
{
    public virtual void TestCSQ()
    {
        Query q1 = new ConstantScoreQuery(new TermQuery(new Term("a", "b")));
        Query q2 = new ConstantScoreQuery(new TermQuery(new Term("a", "c")));
        Query q3 = new ConstantScoreQuery(TermRangeQuery.NewStringRange("a", "b", "c", true, true));
        QueryUtils.Check(q1);
        QueryUtils.Check(q2);
        QueryUtils.CheckEqual(q1, q1);
        QueryUtils.CheckEqual(q2, q2);
        QueryUtils.CheckEqual(q3, q3);
        QueryUtils.CheckUnequal(q1, q2);
        QueryUtils.CheckUnequal(q2, q3);
        QueryUtils.CheckUnequal(q1, q3);
        QueryUtils.CheckUnequal(q1, new TermQuery(new Term("a", "b")));
    }

    // a query for which other queries don't have special rewrite rules
    private class QueryWrapper : Query
    {
        private readonly Query @in;
        internal QueryWrapper(Query @in)
        {
            this.@in = @in;
        }

        public override string ToString(string field)
        {
            return "MockQuery";
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return @in.CreateWeight(searcher, scoreMode, boost);
        }

        public override void Visit(QueryVisitor visitor)
        {
            @in.Visit(visitor);
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && @in.Equals(((QueryWrapper)(other)).@in);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + @in.GetHashCode();
        }
    }

    public virtual void TestConstantScoreQueryAndFilter()
    {
        Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "a", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "b", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        Query filterB = new QueryWrapper(new TermQuery(new Term("field", "b")));
        Query query = new ConstantScoreQuery(filterB);
        IndexSearcher s = NewSearcher(r);
        Query filtered = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(filterB, Occur.FILTER).Build();
        // Query for field:b, Filter field:b
        AssertEquals(1, s.Count(filtered));
        Query filterA = new QueryWrapper(new TermQuery(new Term("field", "a")));
        query = new ConstantScoreQuery(filterA);
        filtered = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(filterB, Occur.FILTER).Build();
        // Query field:b, Filter field:a
        AssertEquals(0, s.Count(filtered));
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        Query q = searcher.Rewrite(new ConstantScoreQuery(pq));
        Weight weight = searcher.CreateWeight(q, ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestConstantBulkScorerForwardsDocIdStream()
    {
        FixedBitSet docs = new FixedBitSet(8);
        docs.Set(1);
        docs.Set(3);
        int[] collected = new int[2];
        int[] count = new int[1];
        BulkScorer scorer = new ConstantScoreQuery.ConstantBulkScorer(new CollectOnceBulkScorer(((collector) => collector.Collect(new BitSetDocIdStream(docs, 0))), 2), null, 2F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.Score(new StreamCollector(collected, count), null, 0, 8));
        AssertArrayEquals(new int[] { 1, 3 }, collected[..count[0]]);
    }

    public virtual void TestConstantBulkScorerForwardsCollectRange()
    {
        BulkScorer scorer = new ConstantScoreQuery.ConstantBulkScorer(new CollectOnceBulkScorer(((collector) => collector.CollectRange(2, 5)), 3), null, 2F);
        int[] range = new int[2];
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, scorer.Score(new RangeCollector(range), null, 0, 8));
        AssertArrayEquals(new int[] { 2, 5 }, range);
    }

    private sealed class CollectOnceBulkScorer(Action<LeafCollector> collect, long cost) : BulkScorer
    {
        public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
        {
            collector.SetScorer(new UnitScorable());
            collect(collector);
            return DocIdSetIterator.NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return cost;
        }
    }

    private sealed class StreamCollector(int[] collected, int[] count) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
            AssertEquals(2F, scorer.Score(), 0F);
        }

        public void Collect(int doc)
        {
            Fail("ConstantBulkScorer should preserve DocIdStream collection");
        }

        public void Collect(DocIdStream stream)
        {
            int[] buffer = new int[collected.Length];
            for (int size = stream.IntoArray(buffer); size != 0; size = stream.IntoArray(buffer))
            {
                Array.Copy(buffer, 0, collected, count[0], size);
                count[0] += size;
            }
        }
    }

    private sealed class RangeCollector(int[] range) : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
            AssertEquals(2F, scorer.Score(), 0F);
        }

        public void Collect(int doc)
        {
            Fail("ConstantBulkScorer should preserve range collection");
        }

        public void CollectRange(int min, int max)
        {
            range[0] = min;
            range[1] = max;
        }
    }

    private sealed class UnitScorable : Scorable
    {
        public override float Score()
        {
            return 1F;
        }
    }

    public virtual void TestRewriteBubblesUpMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new ConstantScoreQuery(MatchNoDocsQuery.INSTANCE);
        AssertEquals(MatchNoDocsQuery.INSTANCE, searcher.Rewrite(query));
    }
}