using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Function.Valuesource;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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
public class TestLongNormValueSource : LuceneTestCase
{
    internal static Lucene.Store.Directory dir;
    internal static IndexReader reader;
    internal static IndexSearcher searcher;
    internal static Analyzer analyzer;
    private static Similarity sim = new ClassicSimilarity();
    [BeforeClass]
    public static void BeforeClass()
    {
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        iwConfig.SetSimilarity(sim);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("text", "this is a test test test", Field.Store.NO));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new TextField("text", "second test", Field.Store.NO));
        iw.AddDocument(doc);
        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        iw.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        searcher = null;
        reader.Dispose();
        reader = null;
        dir.Dispose();
        dir = null;
        analyzer.Dispose();
        analyzer = null;
    }

    public virtual void TestNorm()
    {
        Similarity saved = searcher.GetSimilarity();
        try
        {
            // no norm field (so agnostic to indexed similarity)
            searcher.SetSimilarity(sim);
            AssertHits(new FunctionQuery(new NormValueSource("text")), new float[] { 0F, 0F });
        }
        finally
        {
            searcher.SetSimilarity(saved);
        }
    }

    internal virtual void AssertHits(Query q, float[] scores)
    {
        ScoreDoc[] expected = new ScoreDoc[scores.Length];
        int[] expectedDocs = new int[scores.Length];
        for (int i = 0; i < expected.Length; i++)
        {
            expectedDocs[i] = i;
            expected[i] = new ScoreDoc(i, scores[i]);
        }

        TopDocs docs = searcher.Search(q, 2, new Sort(new SortField("id", SortField.Type.STRING)));
        CheckHits.CheckHits(Random(), q, "", searcher, expectedDocs);
        CheckHits.CheckHitsQuery(q, expected, docs.scoreDocs, expectedDocs);
        CheckHits.CheckExplanations(q, "", searcher);
    }
}