using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Search.Similarities;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Similarities;

public class TestRawTFSimilarity : BaseSimilarityTestCase
{
    private Lucene.Store.Directory directory;
    private IndexReader indexReader;
    private IndexSearcher indexSearcher;
    protected override Similarity GetSimilarity(Random random)
    {
        return new RawTFSimilarity();
    }

    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        using (Lucene.Index.IndexWriter indexWriter = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig()))
        {
            Lucene.Documents.Document document1 = new Lucene.Documents.Document();
            Lucene.Documents.Document document2 = new Lucene.Documents.Document();
            Lucene.Documents.Document document3 = new Lucene.Documents.Document();
            document1.Add(LuceneTestCase.NewTextField("test", "one", Field.Store.YES));
            document2.Add(LuceneTestCase.NewTextField("test", "two two", Field.Store.YES));
            document3.Add(LuceneTestCase.NewTextField("test", "three three three", Field.Store.YES));
            indexWriter.AddDocument(document1);
            indexWriter.AddDocument(document2);
            indexWriter.AddDocument(document3);
            indexWriter.Commit();
        }

        indexReader = DirectoryReader.Open(directory);
        indexSearcher = NewSearcher(indexReader);
        indexSearcher.SetSimilarity(new RawTFSimilarity());
    }

    public override void Dispose()
    {
        IOUtils.Dispose(indexReader, directory);
        base.Dispose();
    }

    public virtual void TestOne()
    {
        ImplTest("one", 1F);
    }

    public virtual void TestTwo()
    {
        ImplTest("two", 2F);
    }

    public virtual void TestThree()
    {
        ImplTest("three", 3F);
    }

    private void ImplTest(string text, float expectedScore)
    {
        Query query = new TermQuery(new Term("test", text));
        TopDocs topDocs = indexSearcher.Search(query, 1);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(expectedScore, topDocs.scoreDocs[0].score, 0.0);
    }

    public virtual void TestBoostQuery()
    {
        Query query = new TermQuery(new Term("test", "three"));
        float boost = 14F;
        TopDocs topDocs = indexSearcher.Search(new BoostQuery(query, boost), 1);
        AssertEquals(1, topDocs.totalHits.value);
        AssertEquals(1, topDocs.scoreDocs.Length);
        AssertEquals(42F, topDocs.scoreDocs[0].score, 0.0);
    }
}
