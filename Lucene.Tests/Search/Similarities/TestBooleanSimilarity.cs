using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Search.Similarities;
using Lucene.Tests.Util;

namespace Lucene.Search.Similarities;

public class TestBooleanSimilarity : BaseSimilarityTestCase
{
    public virtual void TestTermScoreIsEqualToBoost()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Document doc = new Document();
        doc.Add(new StringField("foo", "bar", Field.Store.No));
        doc.Add(new StringField("foo", "baz", Field.Store.No));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new StringField("foo", "bar", Field.Store.No));
        doc.Add(new StringField("foo", "bar", Field.Store.No));
        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = new BooleanSimilarity();
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "bar")), 2);
        AssertEquals(2, topDocs.TotalHits.Value);
        AssertEquals(1F, topDocs.ScoreDocs[0].Score, 0F);
        AssertEquals(1F, topDocs.ScoreDocs[1].Score, 0F);
        topDocs = searcher.Search(new TermQuery(new Term("foo", "baz")), 1);
        AssertEquals(1, topDocs.TotalHits.Value);
        AssertEquals(1F, topDocs.ScoreDocs[0].Score, 0F);
        topDocs = searcher.Search(new BoostQuery(new TermQuery(new Term("foo", "baz")), 3F), 1);
        AssertEquals(1, topDocs.TotalHits.Value);
        AssertEquals(3F, topDocs.ScoreDocs[0].Score, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPhraseScoreIsEqualToBoost()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Similarity = new BooleanSimilarity();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(new TextField("foo", "bar baz quux", Field.Store.No));
        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.Similarity = new BooleanSimilarity();
        PhraseQuery query = new PhraseQuery(2, "foo", "bar", "quux");
        TopDocs topDocs = searcher.Search(query, 2);
        AssertEquals(1, topDocs.TotalHits.Value);
        AssertEquals(1F, topDocs.ScoreDocs[0].Score, 0F);
        topDocs = searcher.Search(new BoostQuery(query, 7), 2);
        AssertEquals(1, topDocs.TotalHits.Value);
        AssertEquals(7F, topDocs.ScoreDocs[0].Score, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSameNormsAsBM25()
    {
        BooleanSimilarity sim1 = new BooleanSimilarity();
        BM25Similarity sim2 = new BM25Similarity();
        for (int iter = 0; iter < 100; ++iter)
        {
            int length = TestUtil.NextInt(Random(), 1, 100);
            int position = Random().NextInt(length);
            int numOverlaps = Random().NextInt(length);
            int maxTermFrequency = 1;
            int uniqueTermCount = 1;
            FieldInvertState state = new FieldInvertState(Version.Latest.Major, "foo", IndexOptions.DocsAndFreqs, position, length, numOverlaps, 100, maxTermFrequency, uniqueTermCount);
            AssertEquals(sim2.ComputeNorm(state), sim1.ComputeNorm(state));
        }
    }

    protected override Similarity GetSimilarity(Random random)
    {
        return new BooleanSimilarity();
    }
}
