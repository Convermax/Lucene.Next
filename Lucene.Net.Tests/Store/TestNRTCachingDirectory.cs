using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Store;
public class TestNRTCachingDirectory : BaseDirectoryTestCase
{
    // TODO: RAMDir used here, because it's still too slow to use e.g. SimpleFS
    // for the threads tests... maybe because of the synchronization in listAll?
    // would be good to investigate further...
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return new NRTCachingDirectory(new ByteBuffersDirectory(), .1 + 2.0 * Random().NextDouble(), .1 + 5.0 * Random().NextDouble());
    }

    public virtual void TestNRTAndCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        NRTCachingDirectory cachedDir = new NRTCachingDirectory(dir, 2.0, 25.0);
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        RandomIndexWriter w = new RandomIndexWriter(Random(), cachedDir, conf);
        LineFileDocs docs = new LineFileDocs(Random());
        int numDocs = TestUtil.NextInt(Random(), 100, 400);
        if (VERBOSE)
        {
            System.@out.Println("TEST: numDocs=" + numDocs);
        }

        IList<BytesRef> ids = new List();
        Org.Apache.Lucene.Index.DirectoryReader r = null;
        for (int docCount = 0; docCount < numDocs; docCount++)
        {
            Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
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
                    Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
            System.@out.Println("FAIL: cached file " + file + " remains after sync");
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
        Org.Apache.Lucene.Store.Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory cachedFSDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(analyzer);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(cachedFSDir, conf);
        writer.Dispose();
        cachedFSDir.Dispose();
    }

    public virtual void TestCreateTempOutputSameName()
    {
        Org.Apache.Lucene.Store.Directory fsDir = FSDirectory.Open(CreateTempDir("verify"));
        NRTCachingDirectory nrtDir = new NRTCachingDirectory(fsDir, 2.0, 25.0);
        string name = "foo_bar_0.tmp";
        nrtDir.CreateOutput(name, IOContext.DEFAULT).Dispose();
        Org.Apache.Lucene.Store.IndexOutput @out = nrtDir.CreateTempOutput("foo", "bar", IOContext.DEFAULT);
        AssertFalse(name.Equals(@out.GetName()));
        @out.Dispose();
        nrtDir.Dispose();
        fsDir.Dispose();
    }

    public virtual void TestUnknownFileSize()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Store.Directory nrtDir1 = new AnonymousNRTCachingDirectory(dir, 1, 1);
        Org.Apache.Lucene.Store.IOContext ioContext = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(3, 42));
        nrtDir1.CreateOutput("foo", ioContext).Dispose();
        nrtDir1.CreateTempOutput("bar", "baz", ioContext).Dispose();
        Org.Apache.Lucene.Store.Directory nrtDir2 = new AnonymousNRTCachingDirectory1(dir, 1, 1);
        ioContext = IOContext.DEFAULT;
        nrtDir2.CreateOutput("foo", ioContext).Dispose();
        nrtDir2.CreateTempOutput("bar", "baz", ioContext).Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousNRTCachingDirectory : NRTCachingDirectory
    {
        protected override bool DoCacheWrite(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            bool cache = base.DoCacheWrite(name, context);
            AssertTrue(cache);
            return cache;
        }
    }

    private sealed class AnonymousNRTCachingDirectory1 : NRTCachingDirectory
    {
        protected override bool DoCacheWrite(string name, Org.Apache.Lucene.Store.IOContext context)
        {
            bool cache = base.DoCacheWrite(name, context);
            AssertFalse(cache);
            return cache;
        }
    }

    public virtual void TestCacheSizeAfterDelete()
    {
        Org.Apache.Lucene.Store.IOContext ioContext = new Org.Apache.Lucene.Store.IOContext(new FlushInfo(3, 40));
        string fn = "f1";
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (NRTCachingDirectory nrt = new NRTCachingDirectory(dir, 1, 1))
        {
            // deletes a closed file
            using (Org.Apache.Lucene.Store.IndexOutput @out = nrt.CreateOutput(fn, ioContext))
            {
                for (int i = 0; i < 10; i++)
                    @out.WriteInt(i);
            }

            DummyAssert.AssertEquals(40, nrt.RamBytesUsed());
            nrt.DeleteFile(fn);
            DummyAssert.AssertEquals(0, nrt.RamBytesUsed());
            // Deletes an unclosed file (write before and after deletion
            using (Org.Apache.Lucene.Store.IndexOutput @out = nrt.CreateOutput(fn, ioContext))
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