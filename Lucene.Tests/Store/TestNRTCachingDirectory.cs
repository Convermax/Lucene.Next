using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Store;
public class TestNRTCachingDirectory : BaseDirectoryTestCase
{
    // TODO: RAMDir used here, because it's still too slow to use e.g. SimpleFS
    // for the threads tests... maybe because of the synchronization in listAll?
    // would be good to investigate further...
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return new NRTCachingDirectory(new ByteBuffersDirectory(), .1 + 2.0 * Random().NextDouble(), .1 + 5.0 * Random().NextDouble());
    }

    public virtual void TestNRTAndCommit()
    {
        Lucene.Store.Directory dir = NewDirectory();
        NRTCachingDirectory cachedDir = new NRTCachingDirectory(dir, 2.0, 25.0);
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        RandomIndexWriter w = new RandomIndexWriter(Random(), cachedDir, conf);
        LineFileDocs docs = new LineFileDocs(Random());
        int numDocs = TestUtil.NextInt(Random(), 100, 400);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numDocs=" + numDocs);
        }

        IList<BytesRef> ids = new List<BytesRef>();
        Lucene.Index.DirectoryReader r = null;
        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            Lucene.Document.Document doc = docs.NextDoc();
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
                    Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
            DummySystem.@out.Println("FAIL: cached file " + file + " remains after sync");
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
        Lucene.Store.Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory cachedFSDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(analyzer);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(cachedFSDir, conf);
        writer.Dispose();
        cachedFSDir.Dispose();
    }

    public virtual void TestCreateTempOutputSameName()
    {
        Lucene.Store.Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory nrtDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        string name = "foo_bar_0.tmp";
        nrtDir.CreateOutput(name, IOContext.DEFAULT).Dispose();
        Lucene.Store.IndexOutput @out = nrtDir.CreateTempOutput("foo", "bar", IOContext.DEFAULT);
        AssertFalse(name.Equals(@out.GetName()));
        @out.Dispose();
        nrtDir.Dispose();
        fsDir.Dispose();
    }

    public virtual void TestUnknownFileSize()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Store.Directory nrtDir1 = new AnonymousNRTCachingDirectory(dir, 1, 1);
        Lucene.Store.IOContext ioContext = IOContext.Flush(new FlushInfo(3, 42));
        nrtDir1.CreateOutput("foo", ioContext).Dispose();
        nrtDir1.CreateTempOutput("bar", "baz", ioContext).Dispose();
        Lucene.Store.Directory nrtDir2 = new AnonymousNRTCachingDirectory1(dir, 1, 1);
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

        protected override bool DoCacheWrite(string name, Lucene.Store.IOContext context)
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

        protected override bool DoCacheWrite(string name, Lucene.Store.IOContext context)
        {
            bool cache = base.DoCacheWrite(name, context);
            AssertFalse(cache);
            return cache;
        }
    }

    public virtual void TestCacheSizeAfterDelete()
    {
        Lucene.Store.IOContext ioContext = IOContext.Flush(new FlushInfo(3, 40));
        string fn = "f1";
        using (Lucene.Store.Directory dir = NewDirectory())
        using (NRTCachingDirectory nrt = new NRTCachingDirectory(dir, 1, 1))
        {
            // deletes a closed file
            using (Lucene.Store.IndexOutput @out = nrt.CreateOutput(fn, ioContext))
            {
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
            }

            DummyAssert.AssertEquals(40, nrt.RamBytesUsed());
            nrt.DeleteFile(fn);
            DummyAssert.AssertEquals(0, nrt.RamBytesUsed());
            // Deletes an unclosed file (write before and after deletion
            using (Lucene.Store.IndexOutput @out = nrt.CreateOutput(fn, ioContext))
            {
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
                nrt.DeleteFile(fn);
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
            }

            DummyAssert.AssertEquals(0, nrt.RamBytesUsed());
        }
    }
}