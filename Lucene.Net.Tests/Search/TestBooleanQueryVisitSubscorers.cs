using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TestBooleanQueryVisitSubscorers : LuceneTestCase
{
    internal Analyzer analyzer;
    internal IndexReader reader;
    internal IndexSearcher searcher;
    internal IndexSearcher scorerSearcher;
    internal Org.Apache.Lucene.Store.Directory dir;
    internal static readonly string F1 = "title";
    internal static readonly string F2 = "body";
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
        dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(analyzer);
        // we will use docids to validate
        config.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        writer.AddDocument(Doc("lucene", "lucene is a very popular search engine library"));
        writer.AddDocument(Doc("solr", "solr is a very popular search server and is using lucene"));
        writer.AddDocument(Doc("nutch", "nutch is an internet search engine with web crawler and is using lucene and hadoop"));
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader, true, false);
        searcher.SetSimilarity(new ClassicSimilarity());
        scorerSearcher = new ScorerIndexSearcher(reader);
        scorerSearcher.SetSimilarity(new CountingSimilarity());
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestDisjunctions()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term(F1, "lucene")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term(F2, "lucene")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term(F2, "search")), BooleanClause.Occur.SHOULD);
        Dictionary<int, int> tfs = GetDocCounts(scorerSearcher, bq.Build());
        // 3 documents
        AssertEquals(3, tfs.Count);
        // f1:lucene + f2:lucene + f2:search
        AssertEquals(3, tfs[0].IntValue());
        // f2:search + f2:lucene
        AssertEquals(2, tfs[1].IntValue());
        // f2:search + f2:lucene
        AssertEquals(2, tfs[2].IntValue());
    }

    public virtual void TestNestedDisjunctions()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term(F1, "lucene")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new TermQuery(new Term(F2, "lucene")), BooleanClause.Occur.SHOULD);
        bq2.Add(new TermQuery(new Term(F2, "search")), BooleanClause.Occur.SHOULD);
        bq.Add(bq2.Build(), BooleanClause.Occur.SHOULD);
        Dictionary<int, int> tfs = GetDocCounts(scorerSearcher, bq.Build());
        // 3 documents
        AssertEquals(3, tfs.Count);
        // f1:lucene + f2:lucene + f2:search
        AssertEquals(3, tfs[0].IntValue());
        // f2:search + f2:lucene
        AssertEquals(2, tfs[1].IntValue());
        // f2:search + f2:lucene
        AssertEquals(2, tfs[2].IntValue());
    }

    public virtual void TestConjunctions()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term(F2, "lucene")), BooleanClause.Occur.MUST);
        bq.Add(new TermQuery(new Term(F2, "is")), BooleanClause.Occur.MUST);
        Dictionary<int, int> tfs = GetDocCounts(scorerSearcher, bq.Build());
        // 3 documents
        AssertEquals(3, tfs.Count);
        // f2:lucene + f2:is
        AssertEquals(2, tfs[0].IntValue());
        // f2:is + f2:is + f2:lucene
        AssertEquals(3, tfs[1].IntValue());
        // f2:is + f2:is + f2:lucene
        AssertEquals(3, tfs[2].IntValue());
    }

    internal static Org.Apache.Lucene.Document.Document Doc(string v1, string v2)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField(F1, v1, Store.YES));
        doc.Add(new TextField(F2, v2, Store.YES));
        return doc;
    }

    internal static Dictionary<int, int> GetDocCounts(IndexSearcher searcher, Query query)
    {
        return searcher.Search(query, new AnonymousCollectorManager());
    }

    private sealed class AnonymousCollectorManager : CollectorManager<MyCollector, Dictionary<int, int>>
    {
        public MyCollector NewCollector()
        {
            return new MyCollector();
        }

        public Dictionary<int, int> Reduce(Collection<MyCollector> collectors)
        {
            Dictionary<int, int> docCounts = new Dictionary();
            foreach (MyCollector myCollector in collectors)
            {
                docCounts.PutAll(myCollector.docCounts);
            }

            return docCounts;
        }
    }

    internal class MyCollector : FilterCollector
    {
        public readonly Dictionary<int, int> docCounts = new Dictionary();
        private readonly HashSet<Scorer> tqsSet = new HashSet();
        internal MyCollector() : base(TopScoreDocCollector.Create(10, int.MaxValue))
        {
        }

        public override LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            int docBase = context.docBase;
            return new AnonymousFilterLeafCollector(base.GetLeafCollector(context), this, docBase);
        }

        private sealed class AnonymousFilterLeafCollector : FilterLeafCollector
        {
            public override void SetScorer(Scorable scorer)
            {
                base.SetScorer(scorer);
                this.pclass.tqsSet.Clear();
                this.pclass.FillLeaves(scorer, this.pclass.tqsSet);
            }

            public override void Collect(int doc)
            {
                int freq = 0;
                foreach (Scorer scorer in this.pclass.tqsSet)
                {
                    if (doc == scorer.DocID())
                    {
                        freq += scorer.Score();
                    }
                }

                this.pclass.docCounts.Put(doc + docBase, freq);
                base.Collect(doc);
            }

            private readonly Org.Apache.Lucene.Search.LeafCollector @in;
            private readonly MyCollector pclass;
            private readonly int docBase;
            public AnonymousFilterLeafCollector(Org.Apache.Lucene.Search.LeafCollector @in, MyCollector pclass, int docBase) : base(@in)
            {
                this.pclass = pclass;
                this.docBase = docBase;
            }
        }

        private void FillLeaves(Scorable scorer, HashSet<Scorer> set)
        {
            if (scorer is TermScorer)
            {
                set.Add((Scorer)(scorer));
            }
            else
            {
                foreach (Scorable.ChildScorable child in scorer.GetChildren())
                {
                    FillLeaves(child.child, set);
                }
            }
        }

        public virtual TopDocs TopDocs()
        {
            return ((TopDocsCollector<object>)(@in)).TopDocs();
        }

        public virtual int Freq(int doc)
        {
            return docCounts[doc];
        }
    }

    public virtual void TestDisjunctionMatches()
    {
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new TermQuery(new Term(F1, "lucene")), Occur.SHOULD);
        bq1.Add(new PhraseQuery(F2, "search", "engine"), Occur.SHOULD);
        Weight w1 = scorerSearcher.CreateWeight(scorerSearcher.Rewrite(bq1.Build()), ScoreMode.COMPLETE, 1);
        Scorer s1 = w1.Scorer(reader.Leaves()[0]);
        AssertEquals(0, s1.GetEnumerator().NextDoc());
        AssertEquals(2, s1.GetChildren().Count);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new TermQuery(new Term(F1, "lucene")), Occur.SHOULD);
        bq2.Add(new PhraseQuery(F2, "search", "library"), Occur.SHOULD);
        Weight w2 = scorerSearcher.CreateWeight(scorerSearcher.Rewrite(bq2.Build()), ScoreMode.COMPLETE, 1);
        Scorer s2 = w2.Scorer(reader.Leaves()[0]);
        AssertEquals(0, s2.GetEnumerator().NextDoc());
        AssertEquals(1, s2.GetChildren().Count);
    }

    public virtual void TestMinShouldMatchMatches()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term(F1, "lucene")), Occur.SHOULD);
        bq.Add(new TermQuery(new Term(F2, "lucene")), Occur.SHOULD);
        bq.Add(new PhraseQuery(F2, "search", "library"), Occur.SHOULD);
        bq.SetMinimumNumberShouldMatch(2);
        Weight w = scorerSearcher.CreateWeight(scorerSearcher.Rewrite(bq.Build()), ScoreMode.COMPLETE, 1);
        Scorer s = w.Scorer(reader.Leaves()[0]);
        AssertEquals(0, s.GetEnumerator().NextDoc());
        AssertEquals(2, s.GetChildren().Count);
    }

    public virtual void TestGetChildrenMinShouldMatchSumScorer()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(F2, "nutch")), Occur.SHOULD);
        query.Add(new TermQuery(new Term(F2, "web")), Occur.SHOULD);
        query.Add(new TermQuery(new Term(F2, "crawler")), Occur.SHOULD);
        query.SetMinimumNumberShouldMatch(2);
        query.Add(new MatchAllDocsQuery(), Occur.MUST);
        ScoreSummary scoreSummary = searcher.Search(query.Build(), new ScorerSummarizingCollectorManager());
        AssertEquals(1, scoreSummary.numHits.Get());
        AssertFalse(scoreSummary.summaries.IsEmpty());
        foreach (string summary in scoreSummary.summaries)
        {
            AssertEquals("ConjunctionScorer\n" + "    MUST ConstantScoreScorer\n" + "    MUST WANDScorer\n" + "            SHOULD TermScorer\n" + "            SHOULD TermScorer\n" + "            SHOULD TermScorer", summary);
        }
    }

    public virtual void TestGetChildrenBoosterScorer()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(F2, "nutch")), Occur.SHOULD);
        query.Add(new TermQuery(new Term(F2, "miss")), Occur.SHOULD);
        ScoreSummary scoreSummary = scorerSearcher.Search(query.Build(), new ScorerSummarizingCollectorManager());
        AssertEquals(1, scoreSummary.numHits.Get());
        AssertFalse(scoreSummary.summaries.IsEmpty());
        foreach (string summary in scoreSummary.summaries)
        {
            AssertEquals("TermScorer", summary);
        }
    }

    private class ScoreSummary
    {
        private readonly IList<string> summaries = new List();
        private readonly AtomicInt32 numHits = new AtomicInt32();
    }

    private class ScorerSummarizingCollectorManager : CollectorManager<ScorerSummarizingCollector, ScoreSummary>
    {
        public virtual ScorerSummarizingCollector NewCollector()
        {
            return new ScorerSummarizingCollector();
        }

        public virtual ScoreSummary Reduce(Collection<ScorerSummarizingCollector> collectors)
        {
            ScoreSummary scoreSummary = new ScoreSummary();
            foreach (ScorerSummarizingCollector collector in collectors)
            {
                scoreSummary.summaries.AddAll(collector.scoreSummary.summaries);
                scoreSummary.numHits.AddAndGet(collector.scoreSummary.numHits.Get());
            }

            return scoreSummary;
        }
    }

    private class ScorerSummarizingCollector : Collector
    {
        private readonly ScoreSummary scoreSummary = new ScoreSummary();
        public virtual ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }

        public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector(this);
        }

        private sealed class AnonymousLeafCollector : LeafCollector
        {
            public void SetScorer(Scorable scorer)
            {
                StringBuilder builder = new StringBuilder();
                SummarizeScorer(builder, scorer, 0);
                this.pclass.scoreSummary.summaries.Add(builder.ToString());
            }

            public void Collect(int doc)
            {
                this.pclass.scoreSummary.numHits.IncrementAndGet();
            }

            private readonly ScorerSummarizingCollector pclass;
            public AnonymousLeafCollector(ScorerSummarizingCollector pclass)
            {
                this.pclass = pclass;
            }
        }

        private static void SummarizeScorer(StringBuilder builder, Scorable scorer, int indent)
        {
            builder.Append(scorer.GetType().GetSimpleName());
            foreach (Scorable.ChildScorable childScorer in scorer.GetChildren())
            {
                Indent(builder, indent + 1).Append(childScorer.relationship).Append(" ");
                SummarizeScorer(builder, childScorer.child, indent + 2);
            }
        }

        private static StringBuilder Indent(StringBuilder builder, int indent)
        {
            if (builder.Length() != 0)
            {
                builder.Append("\n");
            }

            for (int i = 0; i < indent; i++)
            {
                builder.Append("    ");
            }

            return builder;
        }
    }

    // Similarity that just returns the frequency as the score
    private class CountingSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 1;
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            return new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer();
        }

        private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return freq;
            }
        }
    }
}