using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestPrefixInBooleanQuery : LuceneTestCase, IDisposable
{
    private static readonly string FIELD = "name";
    private static Lucene.Store.Directory directory;
    private static IndexReader reader;
    private static IndexSearcher searcher;
    public TestPrefixInBooleanQuery()
    {
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        Lucene.Documents.Field field = NewStringField(FIELD, "meaninglessnames", Field.Store.NO);
        doc.Add(field);
        for (int i = 0; i < 5137; ++i)
        {
            writer.AddDocument(doc);
        }

        field.SetStringValue("tangfulin");
        writer.AddDocument(doc);
        field.SetStringValue("meaninglessnames");
        for (int i = 5138; i < 11377; ++i)
        {
            writer.AddDocument(doc);
        }

        field.SetStringValue("tangfulin");
        writer.AddDocument(doc);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        searcher = null;
        reader.Dispose();
        reader = null;
        directory.Dispose();
        directory = null;
    }

    public virtual void TestPrefixQuery()
    {
        Query query = new PrefixQuery(new Term(FIELD, "tang"));
        AssertEquals("Number of matched documents", 2, searcher.Search(query, 1000).totalHits.value);
    }

    public virtual void TestTermQuery()
    {
        Query query = new TermQuery(new Term(FIELD, "tangfulin"));
        AssertEquals("Number of matched documents", 2, searcher.Search(query, 1000).totalHits.value);
    }

    public virtual void TestTermBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "tangfulin")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(FIELD, "notexistnames")), BooleanClause.Occur.SHOULD);
        AssertEquals("Number of matched documents", 2, searcher.Search(query.Build(), 1000).totalHits.value);
    }

    public virtual void TestPrefixBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new PrefixQuery(new Term(FIELD, "tang")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(FIELD, "notexistnames")), BooleanClause.Occur.SHOULD);
        AssertEquals("Number of matched documents", 2, searcher.Search(query.Build(), 1000).totalHits.value);
    }
}
