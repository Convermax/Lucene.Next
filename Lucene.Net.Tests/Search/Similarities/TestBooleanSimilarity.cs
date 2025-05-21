using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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
public class TestBooleanSimilarity : BaseSimilarityTestCase
{
    public virtual void TestTermScoreIsEqualToBoost()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        doc.Add(new StringField("foo", "baz", Store.NO));
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Store.NO));
        doc.Add(new StringField("foo", "bar", Store.NO));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BooleanSimilarity());
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "bar")), 2);
        AssertEquals(2, topDocs.totalHits.Value());
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        AssertEquals(1F, topDocs.scoreDocs[1].score, 0F);
        topDocs = searcher.Search(new TermQuery(new Term("foo", "baz")), 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        topDocs = searcher.Search(new BoostQuery(new TermQuery(new Term("foo", "baz")), 3F), 1);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(3F, topDocs.scoreDocs[0].score, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPhraseScoreIsEqualToBoost()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetSimilarity(new BooleanSimilarity()));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("foo", "bar baz quux", Store.NO));
        w.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BooleanSimilarity());
        PhraseQuery query = new PhraseQuery(2, "foo", "bar", "quux");
        TopDocs topDocs = searcher.Search(query, 2);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        topDocs = searcher.Search(new BoostQuery(query, 7), 2);
        AssertEquals(1, topDocs.totalHits.Value());
        AssertEquals(7F, topDocs.scoreDocs[0].score, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSameNormsAsBM25()
    {
        BooleanSimilarity sim1 = new BooleanSimilarity();
        BM25Similarity sim2 = new BM25Similarity();
        for (int iter = 0; iter < 100; ++iter)
        {
            int length = TestUtil.NextInt(Random(), 1, 100);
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
        return new BooleanSimilarity();
    }
}