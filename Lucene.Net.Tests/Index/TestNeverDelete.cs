using Org.Apache.Lucene.Document;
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

namespace Org.Apache.Lucene.Index;
public class TestNeverDelete : LuceneTestCase
{
    [SuppressForbidden(reason: "Thread sleep")]
    public virtual void TestIndexing()
    {
        System.IO.DirectoryInfo tmpDir = CreateTempDir("TestNeverDelete");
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

        HashSet<string> allFiles = new HashSet();
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
        int iterations = 0;
        while (++iterations < stopIterations)
        {
            IndexCommit ic = r.GetIndexCommit();
            if (VERBOSE)
            {
                System.@out.Println("TEST: check files: " + ic.GetFileNames());
            }

            allFiles.AddAll(ic.GetFileNames());
            // Make sure no old files were removed
            foreach (string fileName in allFiles)
            {
                AssertTrue("file " + fileName + " does not exist", SlowFileExists(d, fileName));
            }

            Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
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
        public void Run()
        {
            try
            {
                int docCount = 0;
                while (docCount < stopIterations)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                throw new Exception(e);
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