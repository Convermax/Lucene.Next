using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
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
public class TestSimilarity : LuceneTestCase
{
    public class SimpleSimilarity : ClassicSimilarity
    {
        public override float LengthNorm(int length)
        {
            return 1;
        }

        public override float Tf(float freq)
        {
            return freq;
        }

        public override float Idf(long docFreq, long docCount)
        {
            return 1.0F;
        }

        public override Explanation IdfExplain(CollectionStatistics collectionStats, TermStatistics[] stats)
        {
            return Explanation.Match(1.0F, "Inexplicable");
        }
    }

    public virtual void TestSimilarity()
    {
        Org.Apache.Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store, NewIndexWriterConfig(new MockAnalyzer(Random())).SetSimilarity(new SimpleSimilarity()).SetMergePolicy(NewMergePolicy(Random(), false)));
        Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
        d1.Add(NewTextField("field", "a c", Field.Store.YES));
        Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
        d2.Add(NewTextField("field", "a c b", Field.Store.YES));
        writer.AddDocument(d1);
        writer.AddDocument(d2);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new SimpleSimilarity());
        Term a = new Term("field", "a");
        Term b = new Term("field", "b");
        Term c = new Term("field", "c");
        AssertScore(searcher, new TermQuery(b), 1.0F);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(a), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(b), BooleanClause.Occur.SHOULD);
        // System.out.println(bq.toString("field"));
        searcher.Search(bq.Build(), new AnonymousCollectorManager());
        PhraseQuery pq = new PhraseQuery(a.Field(), a.Bytes(), c.Bytes());
        // System.out.println(pq.toString("field"));
        AssertScore(searcher, pq, 1.0F);
        pq = new PhraseQuery(2, a.Field(), a.Bytes(), b.Bytes());
        // System.out.println(pq.toString("field"));
        AssertScore(searcher, pq, 0.5F);
        reader.Dispose();
        store.Dispose();
    }

    private sealed class AnonymousScoreAssertingCollector : ScoreAssertingCollector
    {
        private int @base = 0;
        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + score);
            AssertEquals((float)(doc) + @base + 1, scorer.Score(), 0);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private static void AssertScore(IndexSearcher searcher, Query query, float score)
    {
        searcher.Search(query, new AnonymousCollectorManager1());
    }

    private sealed class AnonymousScoreAssertingCollector1 : ScoreAssertingCollector
    {
        public override void Collect(int doc)
        {
            // System.out.println("Doc=" + doc + " score=" + score);
            AssertEquals(score, scorer.Score(), 0);
        }
    }

    private sealed class AnonymousCollectorManager1 : CollectorManager<SimpleCollector, DummyVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousScoreAssertingCollector1();
        }

        public DummyVoid Reduce(Collection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private abstract class ScoreAssertingCollector : SimpleCollector
    {
        internal Scorable scorer;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }
    }
}