using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMatchAllDocsQuery : LuceneTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
    }

    public virtual void TestQuery()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter iw = new IndexWriter(dir, iwc);
        AddDoc("one", iw);
        AddDoc("two", iw);
        AddDoc("three four", iw);
        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher @is = NewSearcher(ir);
        ScoreDoc[] hits;
        hits = @is.Search(MatchAllDocsQuery.Instance, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals("one", @is.GetStoredFields().GetDocument(hits[0].Doc)["key"]);
        AssertEquals("two", @is.GetStoredFields().GetDocument(hits[1].Doc)["key"]);
        AssertEquals("three four", @is.GetStoredFields().GetDocument(hits[2].Doc)["key"]);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(MatchAllDocsQuery.Instance, Occur.Must);
        bq.Add(MatchAllDocsQuery.Instance, Occur.Must);
        hits = @is.Search(bq.Build(), 1000).ScoreDocs;
        AssertEquals(3, hits.Length);
        bq = new BooleanQuery.Builder();
        bq.Add(MatchAllDocsQuery.Instance, Occur.Must);
        bq.Add(new TermQuery(new Term("key", "three")), Occur.Must);
        hits = @is.Search(bq.Build(), 1000).ScoreDocs;
        AssertEquals(1, hits.Length);
        iw.DeleteDocuments(new Term("key", "one"));
        ir.Dispose();
        ir = DirectoryReader.Open(iw);
        @is = NewSearcher(ir);
        hits = @is.Search(MatchAllDocsQuery.Instance, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestEquals()
    {
        Query q1 = MatchAllDocsQuery.Instance;
        Query q2 = MatchAllDocsQuery.Instance;
        AssertTrue(q1.Equals(q2));
    }

    private void AddDoc(string text, IndexWriter iw)
    {
        Document doc = new Document();
        Field f = NewTextField("key", text, Field.Store.Yes);
        doc.Add(f);
        iw.AddDocument(doc);
    }

    public virtual void TestEarlyTermination()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter iw = new IndexWriter(dir, iwc);
        int numDocs = 500;
        for (int i = 0; i < numDocs; i++)
        {
            AddDoc("doc" + i, iw);
        }

        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher singleThreadedSearcher = NewSearcher(ir, true, true, false);
        int totalHitsThreshold = 200;
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(10, totalHitsThreshold);
        TopDocs topDocs = singleThreadedSearcher.Search(MatchAllDocsQuery.Instance, collectorManager);
        AssertEquals(totalHitsThreshold + 1, topDocs.TotalHits.Value);
        AssertEquals(TotalHitsRelation.GreaterThanOrEqualTo, topDocs.TotalHits.Relation);
        IndexSearcher @is = NewSearcher(ir);
        collectorManager = new TopScoreDocCollectorManager(10, numDocs);
        topDocs = @is.Search(MatchAllDocsQuery.Instance, collectorManager);
        AssertEquals(numDocs, topDocs.TotalHits.Value);
        AssertEquals(TotalHitsRelation.EqualTo, topDocs.TotalHits.Relation);
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }
}
