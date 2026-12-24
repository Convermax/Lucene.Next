using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.Index;

public class TestAssertingLeafReader : LuceneTestCase
{
    public virtual void TestAssertBits()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE));
        // Not deleted:
        w.AddDocument(new Lucene.Document.Document());
        // Does get deleted:
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "0", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.DeleteDocuments(new Term("id", "0"));
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(1, r.Leaves().Count);
        AssertEquals(2, r.MaxDoc());
        AssertEquals(1, r.NumDocs());
        r = new AssertingDirectoryReader((Lucene.Index.DirectoryReader)(r));
        IndexReader r2 = r;
        ThreadWrapper thread = new AnonymousThreadWrapper(r2);
        thread.Start();
        thread.Join();
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            foreach (LeafReaderContext context in r2.Leaves())
            {
                bool dummy = context.Reader().GetLiveDocs()[0];
            }
        }

        private readonly IndexReader r2;
        public AnonymousThreadWrapper(IndexReader r2)
        {
            this.r2 = r2;
        }
    }
}
