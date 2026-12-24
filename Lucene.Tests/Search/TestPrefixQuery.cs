using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Tests.Util.TestUtil;

namespace Lucene.Search;

public class TestPrefixQuery : LuceneTestCase
{
    public virtual void DoTestPrefixQuery()
    {
        Lucene.Store.Directory directory = NewDirectory();
        string[] categories = new string[]
        {
            "/Computers",
            "/Computers/Mac",
            "/Computers/Windows"
        };
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        for (int i = 0; i < categories.Length; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewStringField("category", categories[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        PrefixQuery query = new PrefixQuery(new Term("category", "/Computers"));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("All documents in /Computers category and below", 3, hits.Length);
        query = new PrefixQuery(new Term("category", "/Computers/Mac"));
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("One in /Computers/Mac", 1, hits.Length);
        query = new PrefixQuery(new Term("category", ""));
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("everything", 3, hits.Length);
        writer.Dispose();
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSubBlock()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(AlwaysPostingsFormat(postingsFormat)));
        string[] categories = new string[] { "regular", "request", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewStringField("category", category, Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        PrefixQuery query = new PrefixQuery(new Term("category", "re"));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);

        query = new PrefixQuery(new Term("category", "te"));
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeepSubBlock()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate deep subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(AlwaysPostingsFormat(postingsFormat)));
        string[] categories = new string[] { "regular", "request1", "request2", "request3", "request4", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewStringField("category", category, Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        PrefixQuery query = new PrefixQuery(new Term("category", "re"));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(6, hits.Length);

        query = new PrefixQuery(new Term("category", "te"));
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMatchAll()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewStringField("field", "field", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        PrefixQuery query = new PrefixQuery(new Term("field", ""));
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Search(query, 1000).totalHits.value);
        writer.Dispose();
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestRandomBinaryPrefix()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numTerms = AtLeast(1000);
        HashSet<BytesRef> terms = new HashSet<BytesRef>();
        while (terms.Count < numTerms)
        {
            byte[] bytes = new byte[TestUtil.NextInt(Random(), 1, 10)];
            Random().NextBytes(bytes);
            terms.Add(new BytesRef(bytes));
        }

        IList<BytesRef> termsList = new List<BytesRef>(terms);
        Collections.Shuffle(termsList, Random());
        foreach (BytesRef term in termsList)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewStringField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            byte[] bytes = new byte[Random().NextInt(3)];
            Random().NextBytes(bytes);
            BytesRef prefix = new BytesRef(bytes);
            PrefixQuery q = new PrefixQuery(new Term("field", prefix));
            int count = 0;
            foreach (BytesRef term in termsList)
            {
                if (StringHelper.StartsWith(term, prefix))
                {
                    count++;
                }
            }

            AssertEquals(count, s.Count(q));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}
