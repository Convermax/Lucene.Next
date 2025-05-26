using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

    private void CheckHits(IndexSearcher searcher, Query q, float expectedScore, Type innerScorerClass)
    {
        AtomicInt32 count = new AtomicInt32();
        searcher.Search(q, new AnonymousCollectorManager());
        AssertEquals("invalid number of results", 1, count.Get());
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        private Scorable scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            if (innerScorerClass != null)
            {
                Scorable innerScorer = this.pclass.RootScorer(scorer);
                AssertEquals("inner Scorer is implemented by wrong class", innerScorerClass, innerScorer.GetType());
            }
        }

        public override void Collect(int doc)
        {
            AssertEquals("Score differs from expected", expectedScore, this.scorer.Score(), 0);
            count.IncrementAndGet();
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }

        private readonly AnonymousCollectorManager pclass;
        public AnonymousSimpleCollector(AnonymousCollectorManager pclass)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector(this);
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private Scorable RootScorer(Scorable s)
    {
        while (true)
        {
            try
            {
                Collection<Scorable.ChildScorable> children = s.GetChildren();
                if (children.Count == 0)
                    return s;
                s = children.Stream().FindFirst().Get().Child();
            }
            catch (Exception e)
            {
                // If FakeScorer returns UnsupportedOperationException
                // We catch Exception here to deal with the (impossible) IOException too
                return s;
            }
        }
    }

    public virtual void TestWrapped2Times()
    {
        Org.Apache.Lucene.Store.Directory directory = null;
        IndexReader reader = null;
        IndexSearcher searcher = null;
        try
        {
            directory = NewDirectory();
            RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", "term1", Field.Store.NO));
            doc.Add(NewStringField("field", "term2", Field.Store.NO));
            writer.AddDocument(doc);
            reader = writer.GetReader();
            writer.Dispose();
            // we don't wrap with AssertingIndexSearcher in order to have the original scorer in
            // setScorer.
            searcher = NewSearcher(reader, true, false);
            // to assert on scorer impl
            searcher.SetQueryCache(null);
            BoostQuery csq1 = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("field", "term1"))), 2F);
            BoostQuery csq2 = new BoostQuery(new ConstantScoreQuery(new ConstantScoreQuery(new TermQuery(new Term("field", "term2")))), 5F);
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(csq1, BooleanClause.Occur.SHOULD);
            bq.Add(csq2, BooleanClause.Occur.SHOULD);
            BoostQuery csqbq = new BoostQuery(new ConstantScoreQuery(bq.Build()), 17F);
            CheckHits(searcher, csq1, csq1.GetBoost(), typeof(TermScorer));
            CheckHits(searcher, csq2, csq2.GetBoost(), typeof(TermScorer));
            // for the combined BQ, the scorer should always be BooleanScorer's BucketScorer, because our
            // scorer supports out-of order collection!
            Type bucketScorerClass = typeof(Score);
            CheckHits(searcher, csqbq, csqbq.GetBoost(), bucketScorerClass);
        }
        finally
        {
            IOUtils.Dispose(reader, directory);
        }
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

        public override bool Equals(object other)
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
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("field", "a", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field f = NewTextField("field", "a b", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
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

    public virtual void TestRewriteBubblesUpMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new ConstantScoreQuery(new MatchNoDocsQuery());
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }
}