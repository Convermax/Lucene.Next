using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TestConjunctions : LuceneTestCase
{
    internal Analyzer analyzer;
    internal Org.Apache.Lucene.Store.Directory dir;
    internal IndexReader reader;
    internal IndexSearcher searcher;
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
        searcher = NewSearcher(reader);
        searcher.SetSimilarity(new TFSimilarity());
    }

    internal static Org.Apache.Lucene.Document.Document Doc(string v1, string v2)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField(F1, v1, Store.YES));
        doc.Add(new TextField(F2, v2, Store.YES));
        return doc;
    }

    public virtual void TestTermConjunctionsWithOmitTF()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term(F1, "nutch")), BooleanClause.Occur.MUST);
        bq.Add(new TermQuery(new Term(F2, "is")), BooleanClause.Occur.MUST);
        TopDocs td = searcher.Search(bq.Build(), 3);
        AssertEquals(1, td.totalHits.value);
        // f1:nutch + f2:is + f2:is
        AssertEquals(3F, td.scoreDocs[0].score, 0.001F);
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    // Similarity that returns the TF as score
    private class TFSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            // we dont care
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

    public virtual void TestScorerGetChildren()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        b.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.MUST);
        b.Add(new TermQuery(new Term("field", "b")), BooleanClause.Occur.FILTER);
        Query q = b.Build();
        IndexSearcher s = new IndexSearcher(r);
        s.Search(q, new AnonymousCollectorManager());
        IOUtils.Dispose(r, w, dir);
    }

    private sealed class AnonymousCollectorManager : CollectorManager<TestCollector, DummyVoid>
    {
        public TestCollector NewCollector()
        {
            return new TestCollector();
        }

        public DummyVoid Reduce(Collection<TestCollector> collectors)
        {
            foreach (TestCollector collector in collectors)
            {
                AssertTrue(collector.setScorerCalled.Get());
            }

            return null;
        }
    }

    private class TestCollector : SimpleCollector
    {
        private readonly AtomicBoolean setScorerCalled = new AtomicBoolean(false);
        public virtual void SetWeight(Weight weight)
        {
            BooleanQuery query = (BooleanQuery)(weight.GetQuery());
            IList<BooleanClause> clauseList = query.Clauses();
            AssertEquals(2, clauseList.Count);
            HashSet<string> terms = new HashSet();
            foreach (BooleanClause clause in clauseList)
            {
                Term term = ((TermQuery)(clause.Query())).GetTerm();
                AssertEquals("field", term.Field());
                terms.Add(term.Text());
            }

            AssertEquals(2, terms.Count);
            AssertTrue(terms.Contains("a"));
            AssertTrue(terms.Contains("b"));
        }

        public override void SetScorer(Scorable s)
        {
            Collection<Scorer.ChildScorable> childScorers = s.GetChildren();
            setScorerCalled.Set(true);
            AssertEquals(2, childScorers.Count);
        }

        public override void Collect(int doc)
        {
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }
    }
}