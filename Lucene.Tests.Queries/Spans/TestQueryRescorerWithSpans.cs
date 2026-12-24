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
        searcher.SetSimilarity(new ClassicSimilarity());
        return searcher;
    }

    public virtual void TestBasic()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewStringField("id", "0", Field.Store.YES));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term("field", "oz")), BooleanClause.Occur.SHOULD);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.totalHits.value);
        AssertEquals("0", searcher.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        // Resort using SpanNearQuery:
        SpanTermQuery t1 = new SpanTermQuery(new Term("field", "wizard"));
        SpanTermQuery t2 = new SpanTermQuery(new Term("field", "oz"));
        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { t1, t2 }, 0, true);
        TopDocs hits3 = QueryRescorer.Rescore(searcher, hits, snq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits3.totalHits.value);
        AssertEquals("1", searcher.StoredFields().Document(hits3.scoreDocs[0].doc)["id"]);
        AssertEquals("0", searcher.StoredFields().Document(hits3.scoreDocs[1].doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingSecondPassScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewStringField("id", "0", Field.Store.YES));
        doc.Add(NewTextField("field", "wizard the the the the the oz", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        // 1 extra token, but wizard and oz are close;
        doc.Add(NewTextField("field", "wizard oz the the the the the the", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        // Do ordinary BooleanQuery:
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "wizard")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term("field", "oz")), BooleanClause.Occur.SHOULD);
        IndexSearcher searcher = GetSearcher(r);
        TopDocs hits = searcher.Search(bq.Build(), 10);
        AssertEquals(2, hits.totalHits.value);
        AssertEquals("0", searcher.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", searcher.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        // Resort using SpanNearQuery:
        SpanTermQuery t1 = new SpanTermQuery(new Term("field", "wizard"));
        SpanTermQuery t2 = new SpanTermQuery(new Term("field", "oz"));
        SpanNearQuery snq = new SpanNearQuery(new SpanQuery[] { t1, t2 }, 0, true);
        TopDocs hits3 = QueryRescorer.Rescore(searcher, hits, snq, 2.0, 10);
        // Resorting changed the order:
        AssertEquals(2, hits3.totalHits.value);
        AssertEquals("1", searcher.StoredFields().Document(hits3.scoreDocs[0].doc)["id"]);
        AssertEquals("0", searcher.StoredFields().Document(hits3.scoreDocs[1].doc)["id"]);
        r.Dispose();
        dir.Dispose();
    }
}
