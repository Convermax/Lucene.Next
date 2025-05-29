using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Search.Similarities;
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

namespace Org.Apache.Lucene.Search.Similarities;
public class TestClassicSimilarity : BaseSimilarityTestCase
{
    private Org.Apache.Lucene.Store.Directory directory;
    private IndexReader indexReader;
    private IndexSearcher indexSearcher;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        using (Org.Apache.Lucene.Index.IndexWriter indexWriter = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(new StringField("test", "hit", Store.NO));
            indexWriter.AddDocument(document);
            indexWriter.Commit();
        }

        indexReader = DirectoryReader.Open(directory);
        indexSearcher = NewSearcher(indexReader);
        indexSearcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void TearDown()
    {
        IOUtils.Dispose(indexReader, directory);
        base.TearDown();
    }

    public virtual void TestHit()
    {
        Query query = new TermQuery(new Term("test", "hit"));
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestMiss()
    {
        Query query = new TermQuery(new Term("test", "miss"));
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(0, topDocs.totalHits.Value());
    }

    public virtual void TestEmpty()
    {
        Query query = new TermQuery(new Term("empty", "miss"));
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(0, topDocs.totalHits.Value());
    }

    public virtual void TestBQHit()
    {
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("test", "hit")), Occur.SHOULD).Build();
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestBQHitOrMiss()
    {
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("test", "hit")), Occur.SHOULD).Add(new TermQuery(new Term("test", "miss")), Occur.SHOULD).Build();
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestBQHitOrEmpty()
    {
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("test", "hit")), Occur.SHOULD).Add(new TermQuery(new Term("empty", "miss")), Occur.SHOULD).Build();
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestDMQHit()
    {
        Query query = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term("test", "hit"))), 0);
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestDMQHitOrMiss()
    {
        Query query = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term("test", "hit")), new TermQuery(new Term("test", "miss"))), 0);
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestDMQHitOrEmpty()
    {
        Query query = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term("test", "hit")), new TermQuery(new Term("empty", "miss"))), 0);
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertTrue(topDocs.scoreDocs[0].score != 0);
    }

    public virtual void TestSaneNormValues()
    {
        ClassicSimilarity sim = new ClassicSimilarity();
        TFIDFSimilarity.TFIDFScorer stats = (TFIDFSimilarity.TFIDFScorer)(sim.Scorer(1F, indexSearcher.CollectionStatistics("test")));
        for (int i = 0; i < 256; i++)
        {
            float boost = stats.normTable[i];
            AssertFalse("negative boost: " + boost + ", byte=" + i, boost < 0.0F);
            AssertFalse("inf bost: " + boost + ", byte=" + i, Float.IsInfinite(boost));
            AssertFalse("nan boost for byte=" + i, Float.IsNaN(boost));
            if (i > 0)
            {
                AssertTrue("boost is not decreasing: " + boost + ",byte=" + i, boost < stats.normTable[i - 1]);
            }
        }
    }

    public virtual void TestSameNormsAsBM25()
    {
        ClassicSimilarity sim1 = new ClassicSimilarity();
        BM25Similarity sim2 = new BM25Similarity();
        for (int iter = 0; iter < 100; ++iter)
        {
            int length = TestUtil.NextInt(Random(), 1, 1000);
            int position = Random().NextInt(length);
            int numOverlaps = Random().NextInt(length);
            int maxTermFrequency = 1;
            int uniqueTermCount = 1;
            FieldInvertState state = new FieldInvertState(Version.LATEST.major, "foo", IndexOptions.DOCS_AND_FREQS, position, length, numOverlaps, 100, maxTermFrequency, uniqueTermCount);
            AssertEquals(sim2.ComputeNorm(state), sim1.ComputeNorm(state));
        }
    }

    protected override Similarity GetSimilarity(Random random)
    {
        return new ClassicSimilarity();
    }
}