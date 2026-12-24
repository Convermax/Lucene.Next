using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Search.Similarities;
using Lucene.Tests.Util;

namespace Lucene.Search.Similarities;

public class TestBooleanSimilarity : BaseSimilarityTestCase
{
    public virtual void TestTermScoreIsEqualToBoost()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        doc.Add(new StringField("foo", "baz", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        doc.Add(new StringField("foo", "bar", Field.Store.NO));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BooleanSimilarity());
        TopDocs topDocs = searcher.Search(new TermQuery(new Term("foo", "bar")), 2);
        AssertEquals(2, topDocs.totalHits.value);
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        AssertEquals(1F, topDocs.scoreDocs[1].score, 0F);
        topDocs = searcher.Search(new TermQuery(new Term("foo", "baz")), 1);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        topDocs = searcher.Search(new BoostQuery(new TermQuery(new Term("foo", "baz")), 3F), 1);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(3F, topDocs.scoreDocs[0].score, 0F);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPhraseScoreIsEqualToBoost()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetSimilarity(new BooleanSimilarity()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new TextField("foo", "bar baz quux", Field.Store.NO));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new BooleanSimilarity());
        PhraseQuery query = new PhraseQuery(2, "foo", "bar", "quux");
        TopDocs topDocs = searcher.Search(query, 2);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(1F, topDocs.scoreDocs[0].score, 0F);
        topDocs = searcher.Search(new BoostQuery(query, 7), 2);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(7F, topDocs.scoreDocs[0].score, 0F);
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
            FieldInvertState state = new FieldInvertState(Util.Version.LATEST.major, "foo", IndexOptions.DOCS_AND_FREQS, position, length, numOverlaps, 100, maxTermFrequency, uniqueTermCount);
            AssertEquals(sim2.ComputeNorm(state), sim1.ComputeNorm(state));
        }
    }

    protected override Similarity GetSimilarity(Random random)
    {
        return new BooleanSimilarity();
    }
}
