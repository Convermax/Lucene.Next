using J2N;
using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestNeverDelete : LuceneTestCase
{
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestIndexing()
    {
        System.IO.FileSystemInfo tmpDir = CreateTempDir("TestNeverDelete");
        BaseDirectoryWrapper d = NewFSDirectory(tmpDir);
        RandomIndexWriter w = new RandomIndexWriter(Random(), d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE));
        w.w.GetConfig().SetMaxBufferedDocs(TestUtil.NextInt(Random(), 5, 30));
        w.Commit();
        ThreadWrapper[] indexThreads = new ThreadWrapper[Random().NextInt(4)];
        int stopIterations = AtLeast(100);
        for (int x = 0; x < indexThreads.Length; x++)
        {
            indexThreads[x] = new AnonymousThreadWrapper(stopIterations, w);
            indexThreads[x].SetName("Thread " + x);
            indexThreads[x].Start();
        }

        HashSet<string> allFiles = new HashSet<string>();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
        int iterations = 0;
        while (++iterations < stopIterations)
        {
            IndexCommit ic = r.GetIndexCommit();
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: check files: " + ic.GetFileNames());
            }

            allFiles.AddAll(ic.GetFileNames());
            // Make sure no old files were removed
            foreach (string fileName in allFiles)
            {
                AssertTrue("file " + fileName + " does not exist", SlowFileExists(d, fileName));
            }

            Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
            if (r2 != null)
            {
                r.Dispose();
                r = r2;
            }

            Thread.Sleep(1);
        }

        r.Dispose();
        foreach (ThreadWrapper t in indexThreads)
        {
            t.Join();
        }

        w.Dispose();
        d.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                int docCount = 0;
                while (docCount < stopIterations)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewStringField("dc", "" + docCount, Field.Store.YES));
                    doc.Add(NewTextField("field", "here is some text", Field.Store.YES));
                    w.AddDocument(doc);
                    if (docCount % 13 == 0)
                    {
                        w.Commit();
                    }

                    docCount++;
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly int stopIterations;
        private readonly RandomIndexWriter w;
        public AnonymousThreadWrapper(int stopIterations, RandomIndexWriter w)
        {
            this.stopIterations = stopIterations;
            this.w = w;
        }
    }
}
