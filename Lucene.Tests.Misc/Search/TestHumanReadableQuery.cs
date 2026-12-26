using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Misc.Search;

public class TestHumanReadableQuery : LuceneTestCase
{
    private static IndexSearcher searcher;
    private static IndexReader reader;
    private static Directory directory;
    private static readonly string field = "field";
    public TestHumanReadableQuery()
    {
        directory = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Simple, true));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 100, 1000);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        // writer.infoStream = System.out;
        for (int i = 0; i < 1000; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField(field, English.IntToEnglish(i), Field.Store.Yes));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        searcher = null;
        reader = null;
        directory = null;
        base.Dispose();
    }

    public virtual void TestHitsEqualPhraseQuery()
    {
        PhraseQuery pQuery = new PhraseQuery(field, "seventy", "seven");
        CheckHits.DoCheckHits(Random(), pQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977 });
        string description = "TestPhraseQuery";
        HumanReadableQuery hQuery = new HumanReadableQuery(pQuery, description);
        CheckHits.DoCheckHits(Random(), hQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 777, 877, 977 });
        AssertEquals(description + ":" + pQuery, hQuery.ToString());
    }

    public virtual void TestHitsEqualBooleanQuery()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(field, "seventy")), Occur.Must);
        query.Add(new TermQuery(new Term(field, "seven")), Occur.Must);
        BooleanQuery bQuery = query.Build();
        CheckHits.DoCheckHits(Random(), bQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 877, 977 });
        string description = "TestBooleanQuery";
        HumanReadableQuery hQuery = new HumanReadableQuery(bQuery, description);
        CheckHits.DoCheckHits(Random(), hQuery, field, searcher, new int[] { 77, 177, 277, 377, 477, 577, 677, 770, 771, 772, 773, 774, 775, 776, 777, 778, 779, 877, 977 });
        AssertEquals(description + ":" + bQuery, hQuery.ToString());
    }

    public virtual void TestKnnVectorQuery()
    {
        string description = "TestingKnnVectorQuery";
        KnnFloatVectorQuery kFVQ = new KnnFloatVectorQuery("f1", new float[] { 0, 1 }, 6);
        HumanReadableQuery hQuery = new HumanReadableQuery(kFVQ, description);
        AssertEquals(description + ":" + kFVQ, hQuery.ToString());
        AssertEquals(kFVQ, hQuery.WrappedQuery);
    }
}
