using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Queries.Spans.SpanTestUtil;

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
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewTextField("field", English.IntToEnglish(i), Field.Store.YES));
            writer.AddDocument(doc);
        }

        for (int i = 100; i < 110; i++)
        {
            // doc id 10-19 have 100-109
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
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
