using static Lucene.Queries.Spans.SpanTestUtil;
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

namespace Lucene.Queries.Spans;
public class TestSpansEnum : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Lucene.Store.Directory directory;
    public TestSpansEnum()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        // writer.infoStream = System.out;
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        for (int i = 100; i < 110; i++)
        {
            // doc id 10-19 have 100-109
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        directory.Dispose();
        searcher = null;
        reader = null;
        directory = null;
    }

    private void CheckHits(Query query, int[] results)
    {
        Lucene.Tests.Search.CheckHits.DoCheckHits(Random(), query, "field", searcher, results);
    }

    public virtual void TestSpansEnumOr1()
    {
        CheckHits(SpanOrQuery("field", "one", "two"), new int[] { 1, 2, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 });
    }

    public virtual void TestSpansEnumOr2()
    {
        CheckHits(SpanOrQuery("field", "one", "eleven"), new int[] { 1, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 });
    }

    public virtual void TestSpansEnumOr3()
    {
        CheckHits(SpanOrQuery("field", "twelve", "eleven"), new int[] { });
    }

    public virtual SpanQuery SpanTQ(string s)
    {
        return SpanTermQuery("field", s);
    }

    public virtual void TestSpansEnumOrNot1()
    {
        CheckHits(SpanNotQuery(SpanOrQuery("field", "one", "two"), SpanTermQuery("field", "one")), new int[] { 2, 12 });
    }

    public virtual void TestSpansEnumNotBeforeAfter1()
    {
        CheckHits(SpanNotQuery(SpanTermQuery("field", "hundred"), SpanTermQuery("field", "one")), new int[] { 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 }); // include all "one hundred ..."
    }

    public virtual void TestSpansEnumNotBeforeAfter2()
    {
        CheckHits(SpanNotQuery(SpanTermQuery("field", "hundred"), SpanTermQuery("field", "one"), 1, 0), new int[] { }); // exclude all "one hundred ..."
    }

    public virtual void TestSpansEnumNotBeforeAfter3()
    {
        CheckHits(SpanNotQuery(SpanTermQuery("field", "hundred"), SpanTermQuery("field", "one"), 0, 1), new int[] { 10, 12, 13, 14, 15, 16, 17, 18, 19 }); // exclude "one hundred one"
    }
}