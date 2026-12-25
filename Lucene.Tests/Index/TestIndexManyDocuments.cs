using Lucene.Documents;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexManyDocuments : LuceneTestCase
{
    // TODO: incredibly slow
    [Nightly]
    public virtual void Test()
    {
        Directory dir = NewFSDirectory(CreateTempDir());
        IndexWriterConfig iwc = new IndexWriterConfig();
        iwc.SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 2000));
        int numDocs = AtLeast(10000);
        IndexWriter w = new IndexWriter(dir, iwc);
        AtomicInt32 count = new AtomicInt32();
        ThreadWrapper[] threads = new ThreadWrapper[2];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(count, numDocs, w);
            threads[i].Start();
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        AssertEquals("lost " + (numDocs - w.GetDocStats().maxDoc) + " documents; maxBufferedDocs=" + iwc.GetMaxBufferedDocs(), numDocs, w.GetDocStats().maxDoc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(numDocs, r.MaxDoc());
        IOUtils.Dispose(r, dir);
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            while (count.GetAndIncrement() < numDocs)
            {
                Document doc = new Document();
                doc.Add(NewTextField("field", "text", Field.Store.No));
                try
                {
                    w.AddDocument(doc);
                }
                catch (IOException ioe)
                {
                    throw new Exception(nameof(IOException), ioe);
                }
            }
        }

        private readonly AtomicInt32 count;
        private readonly int numDocs;
        private readonly IndexWriter w;
        public AnonymousThreadWrapper(AtomicInt32 count, int numDocs, IndexWriter w)
        {
            this.count = count;
            this.numDocs = numDocs;
            this.w = w;
        }
    }
}
