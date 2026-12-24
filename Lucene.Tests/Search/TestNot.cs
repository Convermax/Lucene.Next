using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestNot : LuceneTestCase
{
    public virtual void DoTestNot()
    {
        Lucene.Store.Directory store = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), store);
        Lucene.Documents.Document d1 = new Lucene.Documents.Document();
        d1.Add(NewTextField("field", "a b", Field.Store.YES));
        writer.AddDocument(d1);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("field", "b")), BooleanClause.Occur.MUST_NOT);
        ScoreDoc[] hits = searcher.Search(query.Build(), 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        writer.Dispose();
        reader.Dispose();
        store.Dispose();
    }
}
