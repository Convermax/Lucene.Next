using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Function;
public class TestIndexReaderFunctions : LuceneTestCase
{
    internal static Lucene.Store.Directory dir;
    internal static Analyzer analyzer;
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    internal static readonly IList<string[]> documents = DummyArrays.AsList(new string[] { "0", "3.63", "5.2", "35", "4343", "test", "this is a test test test", "2.13", "3.69", "-0.11", "1", "7", "5" }, new string[] { "1", "5.65", "9.3", "54", "1954", "bar", "second test", "12.79", "123.456", "0.01", "12", "900", "-1" });
    public TestIndexReaderFunctions()
    {
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        foreach (string[] doc in documents)
        {
            Lucene.Document.Document document = new Lucene.Document.Document();
            document.Add(new StringField("id", doc[0], Field.Store.NO));
            document.Add(new SortedDocValuesField("id", new BytesRef(doc[0])));
            document.Add(new StringField("string", doc[5], Field.Store.NO));
            document.Add(new SortedDocValuesField("string", new BytesRef(doc[5])));
            document.Add(new TextField("text", doc[6], Field.Store.NO));
            iw.AddDocument(document);
        }

        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        iw.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(reader, dir, analyzer);
        searcher = null;
        reader = null;
        dir = null;
        analyzer = null;
    }

    public virtual void TestDocFreq()
    {
        DoubleValuesSource vs = IndexReaderFunctions.DocFreq(new Term("text", "test"));
        AssertHits(vs, new float[] { 2F, 2F });
        AssertEquals("docFreq(text:test)", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestMaxDoc()
    {
        DoubleValuesSource vs = IndexReaderFunctions.MaxDoc();
        AssertHits(vs, new float[] { 2F, 2F });
        AssertEquals("maxDoc()", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestNumDocs()
    {
        DoubleValuesSource vs = IndexReaderFunctions.NumDocs();
        AssertHits(vs, new float[] { 2F, 2F });
        AssertEquals("numDocs()", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestSumTotalTermFreq()
    {
        LongValuesSource vs = IndexReaderFunctions.SumTotalTermFreq("text");
        AssertHits(vs.ToDoubleValuesSource(), new float[] { 8F, 8F });
        AssertEquals("sumTotalTermFreq(text)", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestTermFreq()
    {
        AssertHits(IndexReaderFunctions.TermFreq(new Term("string", "bar")), new float[] { 0F, 1F });
        AssertHits(IndexReaderFunctions.TermFreq(new Term("text", "test")), new float[] { 3F, 1F });
        AssertHits(IndexReaderFunctions.TermFreq(new Term("bogus", "bogus")), new float[] { 0F, 0F });
        AssertEquals("termFreq(string:bar)", IndexReaderFunctions.TermFreq(new Term("string", "bar")).ToString());
        AssertCacheable(IndexReaderFunctions.TermFreq(new Term("text", "test")), true);
    }

    public virtual void TestTotalTermFreq()
    {
        DoubleValuesSource vs = IndexReaderFunctions.TotalTermFreq(new Term("text", "test"));
        AssertHits(vs, new float[] { 4F, 4F });
        AssertEquals("totalTermFreq(text:test)", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestNumDeletedDocs()
    {
        DoubleValuesSource vs = IndexReaderFunctions.NumDeletedDocs();
        AssertHits(vs, new float[] { 0, 0 });
        AssertEquals("numDeletedDocs()", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestSumDocFreq()
    {
        DoubleValuesSource vs = IndexReaderFunctions.SumDocFreq("text");
        AssertHits(vs, new float[] { 6, 6 });
        AssertEquals("sumDocFreq(text)", vs.ToString());
        AssertCacheable(vs, false);
    }

    public virtual void TestDocCount()
    {
        DoubleValuesSource vs = IndexReaderFunctions.DocCount("text");
        AssertHits(vs, new float[] { 2, 2 });
        AssertEquals("docCount(text)", vs.ToString());
        AssertCacheable(vs, false);
    }

    internal virtual void AssertCacheable(DoubleValuesSource vs, bool expected)
    {
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, vs);
        Weight w = searcher.CreateWeight(q, ScoreMode.COMPLETE, 1);
        LeafReaderContext ctx = reader.Leaves()[0];
        AssertEquals(expected, w.IsCacheable(ctx));
    }

    internal virtual void AssertCacheable(LongValuesSource vs, bool expected)
    {
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, vs.ToDoubleValuesSource());
        Weight w = searcher.CreateWeight(q, ScoreMode.COMPLETE, 1);
        LeafReaderContext ctx = reader.Leaves()[0];
        AssertEquals(expected, w.IsCacheable(ctx));
    }

    internal virtual void AssertHits(DoubleValuesSource vs, float[] scores)
    {
        Query q = new FunctionScoreQuery(MatchAllDocsQuery.INSTANCE, vs);
        ScoreDoc[] expected = new ScoreDoc[scores.Length];
        int[] expectedDocs = new int[scores.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            expectedDocs[i] = i;
            expected[i] = new ScoreDoc(i, scores[i]);
        }

        TopDocs docs = searcher.Search(q, documents.Count, new Sort(new SortField("id", SortField.Type.STRING)), true);
        CheckHits.DoCheckHits(Random(), q, "", searcher, expectedDocs);
        CheckHits.CheckHitsQuery(q, expected, docs.scoreDocs, expectedDocs);
        CheckHits.CheckExplanations(q, "", searcher);
        AssertSort(vs, expected);
    }

    internal virtual void AssertSort(DoubleValuesSource vs, ScoreDoc[] expected)
    {
        bool reversed = Random().NextBoolean();
        DummyArrays.Sort(expected,WrapperUtils.Create<ScoreDoc>((a, b) => reversed ? (int)((b.score - a.score)) : (int)((a.score - b.score))));
        int[] expectedDocs = new int[expected.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            expectedDocs[i] = expected[i].doc;
        }

        TopDocs docs = searcher.Search(MatchAllDocsQuery.INSTANCE, expected.Length, new Sort(vs.GetSortField(reversed)));
        CheckHits.CheckHitsQuery(MatchAllDocsQuery.INSTANCE, expected, docs.scoreDocs, expectedDocs);
    }
}