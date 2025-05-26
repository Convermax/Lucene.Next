using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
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
public class TestUsageTrackingFilterCachingPolicy : LuceneTestCase
{
    public virtual void TestCostlyFilter()
    {
        AssertTrue(UsageTrackingQueryCachingPolicy.IsCostly(new PrefixQuery(new Term("field", "prefix"))));
        AssertTrue(UsageTrackingQueryCachingPolicy.IsCostly(IntPoint.NewRangeQuery("intField", 1, 1000)));
        AssertFalse(UsageTrackingQueryCachingPolicy.IsCostly(new TermQuery(new Term("field", "value"))));
    }

    public virtual void TestNeverCacheMatchAll()
    {
        Query q = new MatchAllDocsQuery();
        UsageTrackingQueryCachingPolicy policy = new UsageTrackingQueryCachingPolicy();
        for (int i = 0; i < 1000; ++i)
        {
            policy.OnUse(q);
        }

        AssertFalse(policy.ShouldCache(q));
    }

    public virtual void TestNeverCacheTermFilter()
    {
        Query q = new TermQuery(new Term("foo", "bar"));
        UsageTrackingQueryCachingPolicy policy = new UsageTrackingQueryCachingPolicy();
        for (int i = 0; i < 1000; ++i)
        {
            policy.OnUse(q);
        }

        AssertFalse(policy.ShouldCache(q));
    }

    public virtual void TestNeverCacheDocValuesFieldExistsFilter()
    {
        Query q = new FieldExistsQuery("foo");
        UsageTrackingQueryCachingPolicy policy = new UsageTrackingQueryCachingPolicy();
        for (int i = 0; i < 1000; ++i)
        {
            policy.OnUse(q);
        }

        AssertFalse(policy.ShouldCache(q));
    }

    public virtual void TestBooleanQueries()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(new Org.Apache.Lucene.Document.Document());
        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        UsageTrackingQueryCachingPolicy policy = new UsageTrackingQueryCachingPolicy();
        LRUQueryCache cache = new LRUQueryCache(10, long.MaxValue, ((ctx) => true), Float.POSITIVE_INFINITY);
        searcher.SetQueryCache(cache);
        searcher.SetQueryCachingPolicy(policy);
        DummyQuery q1 = new DummyQuery(1);
        DummyQuery q2 = new DummyQuery(2);
        BooleanQuery bq = new BooleanQuery.Builder().Add(q1, Occur.SHOULD).Add(q2, Occur.SHOULD).Build();
        for (int i = 0; i < 3; ++i)
        {
            searcher.Count(bq);
        }

        // nothing cached yet, too early
        AssertEquals(0, cache.GetCacheSize());
        searcher.Count(bq);
        // the bq got cached, but not q1 and q2
        AssertEquals(1, cache.GetCacheSize());
        for (int i = 0; i < 10; ++i)
        {
            searcher.Count(bq);
        }

        AssertEquals(1, cache.GetCacheSize()); // q1 and q2 still not cached since we do not pull scorers on them
        searcher.Count(q1);
        // q1 used on its own -> cached
        AssertEquals(2, cache.GetCacheSize());
        reader.Dispose();
        dir.Dispose();
    }

    private class DummyQuery : Query
    {
        private readonly int id;
        internal DummyQuery(int id)
        {
            this.id = id;
        }

        public override string ToString(string field)
        {
            return "dummy";
        }

        public override bool Equals(object obj)
        {
            return SameClassAs(obj) && ((DummyQuery)(obj)).id == id;
        }

        public override int GetHashCode()
        {
            return id;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, scoreMode);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorer = new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.All(1));
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }
    }
}