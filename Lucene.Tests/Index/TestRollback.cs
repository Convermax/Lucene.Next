using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestRollback : LuceneTestCase
{
    // LUCENE-2536
    public virtual void TestRollbackIntegrityWithBufferFlush()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter rw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(NewStringField("pk", Convert.ToString(i), Field.Store.YES));
            rw.AddDocument(doc);
        }

        rw.Dispose();
        // If buffer size is small enough to cause a flush, errors ensue...
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetOpenMode(IndexWriterConfig.OpenMode.APPEND));
        for (int i = 0; i < 3; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            string value = Convert.ToString(i);
            doc.Add(NewStringField("pk", value, Field.Store.YES));
            doc.Add(NewStringField("text", "foo", Field.Store.YES));
            w.UpdateDocument(new Term("pk", value), doc);
        }

        w.Rollback();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals("index should contain same number of docs post rollback", 5, r.NumDocs());
        r.Dispose();
        dir.Dispose();
    }
}
