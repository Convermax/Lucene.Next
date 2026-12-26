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
        Directory dir = NewDirectory();
        RandomIndexWriter rw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Document doc = new Document();
            doc.Add(NewStringField("pk", Convert.ToString(i), Field.Store.Yes));
            rw.AddDocument(doc);
        }

        rw.Dispose();
        // If buffer size is small enough to cause a flush, errors ensue...
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.OpenMode = OpenMode.Append;
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 3; i++)
        {
            Document doc = new Document();
            string value = Convert.ToString(i);
            doc.Add(NewStringField("pk", value, Field.Store.Yes));
            doc.Add(NewStringField("text", "foo", Field.Store.Yes));
            w.UpdateDocument(new Term("pk", value), doc);
        }

        w.Rollback();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals("index should contain same number of docs post rollback", 5, r.NumDocs);
        r.Dispose();
        dir.Dispose();
    }
}
