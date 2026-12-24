using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Store;

public class TestNRTCachingDirectory : BaseDirectoryTestCase
{
    // TODO: RAMDir used here, because it's still too slow to use e.g. SimpleFS
    // for the threads tests... maybe because of the synchronization in listAll?
    // would be good to investigate further...
    protected override Directory GetDirectory(FileSystemInfo path)
    {
        return new NRTCachingDirectory(new ByteBuffersDirectory(), .1 + 2.0 * Random().NextDouble(), .1 + 5.0 * Random().NextDouble());
    }

    public virtual void TestNRTAndCommit()
    {
        Directory dir = NewDirectory();
        NRTCachingDirectory cachedDir = new NRTCachingDirectory(dir, 2.0, 25.0);
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        RandomIndexWriter w = new RandomIndexWriter(Random(), cachedDir, conf);
        LineFileDocs docs = new LineFileDocs(Random());
        int numDocs = TestUtil.NextInt(Random(), 100, 400);
        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: numDocs=" + numDocs);
        }

        IList<BytesRef> ids = new List<BytesRef>();
        DirectoryReader r = null;
        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            Document doc = docs.NextDoc();
            ids.Add(new BytesRef(doc["docid"]));
            w.AddDocument(doc);
            if (Random().NextInt(20) == 17)
            {
                if (r == null)
                {
                    r = DirectoryReader.Open(w.w);
                }
                else
                {
                    DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                    if (r2 != null)
                    {
                        r.Dispose();
                        r = r2;
                    }
                }

                AssertEquals(1 + docCount, r.NumDocs());
                IndexSearcher s = NewSearcher(r);
                // Just make sure search can run; we can't assert
                // totHits since it could be 0
                s.Search(new TermQuery(new Term("body", "the")), 10); // System.out.println("tot hits " + hits.totalHits);
            }
        }

        if (r != null)
        {
            r.Dispose();
        }

        // Close should force cache to clear since all files are sync'd
        w.Dispose();
        string[] cachedFiles = cachedDir.ListCachedFiles();
        foreach (string file in cachedFiles)
        {
            JavaSystem.@out.Println("FAIL: cached file " + file + " remains after sync");
        }

        AssertEquals(0, cachedFiles.Length);
        r = DirectoryReader.Open(dir);
        foreach (BytesRef id in ids)
        {
            AssertEquals(1, r.DocFreq(new Term("docid", id)));
        }

        r.Dispose();
        cachedDir.Dispose();
        docs.Dispose();
    }

    // NOTE: not a test; just here to make sure the code frag
    // in the javadocs is correct!
    public virtual void VerifyCompiles()
    {
        Analyzer analyzer = null;
        Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory cachedFSDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        IndexWriterConfig conf = new IndexWriterConfig(analyzer);
        IndexWriter writer = new IndexWriter(cachedFSDir, conf);
        writer.Dispose();
        cachedFSDir.Dispose();
    }

    public virtual void TestCreateTempOutputSameName()
    {
        Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory nrtDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        string name = "foo_bar_0.tmp";
        nrtDir.CreateOutput(name, IOContext.DEFAULT).Dispose();
        IndexOutput @out = nrtDir.CreateTempOutput("foo", "bar", IOContext.DEFAULT);
        AssertFalse(name.Equals(@out.GetName()));
        @out.Dispose();
        nrtDir.Dispose();
        fsDir.Dispose();
    }

    public virtual void TestUnknownFileSize()
    {
        Directory dir = NewDirectory();
        Directory nrtDir1 = new AnonymousNRTCachingDirectory(dir, 1, 1);
        IOContext ioContext = IOContext.Flush(new FlushInfo(3, 42));
        nrtDir1.CreateOutput("foo", ioContext).Dispose();
        nrtDir1.CreateTempOutput("bar", "baz", ioContext).Dispose();
        Directory nrtDir2 = new AnonymousNRTCachingDirectory1(dir, 1, 1);
        ioContext = IOContext.DEFAULT;
        nrtDir2.CreateOutput("foo", ioContext).Dispose();
        nrtDir2.CreateTempOutput("bar", "baz", ioContext).Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousNRTCachingDirectory : NRTCachingDirectory
    {
        public AnonymousNRTCachingDirectory(Directory @delegate, double maxMergeSizeMB, double maxCachedMB) : base(@delegate, maxMergeSizeMB, maxCachedMB)
        {
        }

        protected override bool DoCacheWrite(string name, IOContext context)
        {
            bool cache = base.DoCacheWrite(name, context);
            AssertTrue(cache);
            return cache;
        }
    }

    private sealed class AnonymousNRTCachingDirectory1 : NRTCachingDirectory
    {
        public AnonymousNRTCachingDirectory1(Directory @delegate, double maxMergeSizeMB, double maxCachedMB) : base(@delegate, maxMergeSizeMB, maxCachedMB)
        {
        }

        protected override bool DoCacheWrite(string name, IOContext context)
        {
            bool cache = base.DoCacheWrite(name, context);
            AssertFalse(cache);
            return cache;
        }
    }

    public virtual void TestCacheSizeAfterDelete()
    {
        IOContext ioContext = IOContext.Flush(new FlushInfo(3, 40));
        string fn = "f1";
        using (Directory dir = NewDirectory())
        using (NRTCachingDirectory nrt = new NRTCachingDirectory(dir, 1, 1))
        {
            // deletes a closed file
            using (IndexOutput @out = nrt.CreateOutput(fn, ioContext))
            {
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
            }

            JUnitAssert.AssertEquals(40, nrt.RamBytesUsed());
            nrt.DeleteFile(fn);
            JUnitAssert.AssertEquals(0, nrt.RamBytesUsed());
            // Deletes an unclosed file (write before and after deletion
            using (IndexOutput @out = nrt.CreateOutput(fn, ioContext))
            {
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
                nrt.DeleteFile(fn);
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
            }

            JUnitAssert.AssertEquals(0, nrt.RamBytesUsed());
        }
    }
}
