using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Search.BooleanClause;

namespace Lucene.Search;

public class TestTotalHitCountCollector : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("string", "a" + i, Field.Store.NO));
            doc.Add(new StringField("string", "b" + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        writer.Dispose();
        Concurrency concurrency = RandomizedTest.RandomFrom(Enum.GetValues<Concurrency>());
        IndexSearcher searcher = NewSearcher(reader, true, true, concurrency);
        TotalHitCountCollectorManager collectorManager = new TotalHitCountCollectorManager(searcher.GetSlices());
        int totalHits = searcher.Search(MatchAllDocsQuery.INSTANCE, collectorManager);
        AssertEquals(5, totalHits);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "a1")), Occur.SHOULD).Add(new TermQuery(new Term("string", "b3")), Occur.SHOULD).Build();
        totalHits = searcher.Search(query, collectorManager);
        AssertEquals(2, totalHits);
        reader.Dispose();
        indexStore.Dispose();
    }
}
