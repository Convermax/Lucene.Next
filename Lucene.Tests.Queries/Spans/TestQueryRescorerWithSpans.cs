using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestQueryRescorerWithSpans : LuceneTestCase
{
    private IndexSearcher GetSearcher(IndexReader r)
    {
        IndexSearcher searcher = NewSearcher(r);
        // We rely on more tokens = lower score:
        searcher.Similarity = new ClassicSimilarity();
        return searcher;
    }

    public virtual void TestBasic()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Resort using SpanNearQuery:
        SpanTermQuery t1 = new SpanTermQuery(new Term("field", "wizard"));
        SpanTermQuery t2 = new SpanTermQuery(new Term("field", "oz"));
        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { t1, t2 }, 0, true);
        TopDocs hits3 = QueryRescorer.Rescore(searcher, hits, snq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits3.TotalHits.Value);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits3.ScoreDocs[0].Doc)["id"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits3.ScoreDocs[1].Doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingSecondPassScore()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(NewStringField("id", "0", Field.Store.Yes));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(NewStringField("id", "1", Field.Store.Yes));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "oz")), Occur.Should);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.TotalHits.Value);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[0].Doc)["id"]);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits.ScoreDocs[1].Doc)["id"]);
        // Resort using SpanNearQuery:
        SpanTermQuery t1 = new SpanTermQuery(new Term("field", "wizard"));
        SpanTermQuery t2 = new SpanTermQuery(new Term("field", "oz"));
        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { t1, t2 }, 0, true);
        TopDocs hits3 = QueryRescorer.Rescore(searcher, hits, snq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits3.TotalHits.Value);
        AssertEquals("1", searcher.GetStoredFields().GetDocument(hits3.ScoreDocs[0].Doc)["id"]);
        AssertEquals("0", searcher.GetStoredFields().GetDocument(hits3.ScoreDocs[1].Doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }
}
