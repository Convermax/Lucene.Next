using Lucene.Documents;
using Lucene.Queries.Function.ValueSources;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Queries.Function;

public class TestLongNormValueSource : LuceneTestCase
{
    public virtual void TestNorm()
    {
        Similarity sim = new ClassicSimilarity();
        var field = "text";
        var analyzer = new MockAnalyzer(Random());
        var dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        iwConfig.SetSimilarity(sim);
        try
        {
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig))
            {
                // the leading number is the number of terms / positions for that value
                var store = Field.Store.YES;
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new StringField("id", "6", store));
                doc.Add(new TextField(field, "this is a test test test", store));
                iw.AddDocument(doc);
                doc = new Lucene.Documents.Document();
                doc.Add(new StringField("id", "2", store));
                doc.Add(new TextField(field, "second test", store));
                iw.AddDocument(doc);
                IndexSearcher searcher;
                using (var reader = iw.GetReader())
                {
                    searcher = NewSearcher(reader);
                    searcher.SetSimilarity(sim);
                    Query q = new FunctionQuery(new NormValueSource(field));
                    TopDocs docs = searcher.Search(q, searcher.GetIndexReader().NumDocs(), new Sort(), true);
                    var expectedDocIds = new int[]
                    {
                        1,
                        0
                    };
                    var expectedScoreDocs = new ScoreDoc[]
                    {
                        new ScoreDoc(1, 0.70710677F),
                        new ScoreDoc(0, 0.4082483F)
                    };
                    CheckHits.CheckHitsQuery(q, expectedScoreDocs, docs.scoreDocs, expectedDocIds);
                    CheckHits.CheckExplanations(q, "", searcher);
                    var storedFields = searcher.GetIndexReader().StoredFields();
                    AssertEquals("2", storedFields.Document(expectedDocIds[0])["id"]);
                    AssertEquals("6", storedFields.Document(expectedDocIds[1])["id"]);
                }
            }
        }
        finally
        {
            dir.Dispose();
            analyzer.Dispose();
        }
    }
}
