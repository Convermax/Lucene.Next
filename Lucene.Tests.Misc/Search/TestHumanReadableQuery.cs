using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Misc.Search;
public class TestHumanReadableQuery : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    private static readonly string field = "field";
    [BeforeClass]
    public static void BeforeClass()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        // writer.infoStream = System.out;
        for (int i = 0; i < 1000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField(field, English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    [AfterClass]
    public static void AfterClass()
    {
        reader.Dispose();
        directory.Dispose();
        searcher = null;
        reader = null;
        directory = null;
    }

    public virtual void TestHitsEqualPhraseQuery()
    {
        PhraseQuery pQuery = new PhraseQuery(field, "seventy", "seven");
        CheckHits.CheckHits(Random(), pQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977 });
        string description = "TestPhraseQuery";
        HumanReadableQuery hQuery = new HumanReadableQuery(pQuery, description);
        CheckHits.CheckHits(Random(), hQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977 });
        AssertEquals(description + ":" + pQuery, hQuery.ToString());
    }

    public virtual void TestHitsEqualBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "seventy")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(field, "seven")), BooleanClause.Occur.MUST);
        BooleanQuery bQuery = query.Build();
        CheckHits.CheckHits(Random(), bQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 877, 977 });
        string description = "TestBooleanQuery";
        HumanReadableQuery hQuery = new HumanReadableQuery(bQuery, description);
        CheckHits.CheckHits(Random(), hQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 877, 977 });
        AssertEquals(description + ":" + bQuery, hQuery.ToString());
    }

    public virtual void TestKnnVectorQuery()
    {
        string description = "TestingKnnVectorQuery";
        KnnFloatVectorQuery kFVQ = new KnnFloatVectorQuery("f1", new float[] { 0, 1 }, 6);
        HumanReadableQuery hQuery = new HumanReadableQuery(kFVQ, description);
        AssertEquals(description + ":" + kFVQ, hQuery.ToString());
        AssertEquals(kFVQ, hQuery.GetWrappedQuery());
    }
}