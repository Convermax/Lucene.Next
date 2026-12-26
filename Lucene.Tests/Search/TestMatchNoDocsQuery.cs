using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestMatchNoDocsQuery : LuceneTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
    }

    public virtual void TestSimple()
    {
        MatchNoDocsQuery query = MatchNoDocsQuery.Instance;
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"\")");
        query = new MatchNoDocsQuery("field 'title' not found");
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"field 'title' not found\")");
        Query rewrite = query.Rewrite(null);
        AssertTrue(rewrite is MatchNoDocsQuery);
        AssertEquals(rewrite.ToString(), "MatchNoDocsQuery(\"field 'title' not found\")");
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
        AddDoc("three", iw);
        IndexReader ir = DirectoryReader.Open(iw);
        IndexSearcher searcher = new IndexSearcher(ir);
        Query query = new MatchNoDocsQuery("field not found");
        AssertEquals(searcher.Count(query), 0);
        ScoreDoc[] hits;
        hits = searcher.Search(MatchNoDocsQuery.Instance, 1000).ScoreDocs;
        AssertEquals(0, hits.Length);
        AssertEquals(query.ToString(), "MatchNoDocsQuery(\"field not found\")");
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new BooleanClause(new TermQuery(new Term("key", "five")), Occur.Should));
        bq.Add(new BooleanClause(new MatchNoDocsQuery("field not found"), Occur.Must));
        query = bq.Build();
        AssertEquals(searcher.Count(query), 0);
        hits = searcher.Search(MatchNoDocsQuery.Instance, 1000).ScoreDocs;
        AssertEquals(0, hits.Length);
        AssertEquals(query.ToString(), "key:five +MatchNoDocsQuery(\"field not found\")");
        bq = new BooleanQuery.Builder();
        bq.Add(new BooleanClause(new TermQuery(new Term("key", "one")), Occur.Should));
        bq.Add(new BooleanClause(new MatchNoDocsQuery("field not found"), Occur.Should));
        query = bq.Build();
        AssertEquals(query.ToString(), "key:one MatchNoDocsQuery(\"field not found\")");
        AssertEquals(searcher.Count(query), 1);
        hits = searcher.Search(query, 1000).ScoreDocs;
        Query rewrite = query.Rewrite(searcher);
        AssertEquals(1, hits.Length);
        AssertEquals(rewrite.ToString(), "key:one");
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestEquals()
    {
        Query q1 = MatchNoDocsQuery.Instance;
        Query q2 = MatchNoDocsQuery.Instance;
        AssertTrue(q1.Equals(q2));
        QueryUtils.Check(q1);
    }

    private void AddDoc(string text, IndexWriter iw)
    {
        Document doc = new Document();
        Field f = NewTextField("key", text, Field.Store.Yes);
        doc.Add(f);
        iw.AddDocument(doc);
    }
}
