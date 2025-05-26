using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestNRTReaderWithThreads : LuceneTestCase
{
    internal AtomicInt32 seq = new AtomicInt32(1);
    public virtual void TestIndexing()
    {
        Org.Apache.Lucene.Store.Directory mainDir = NewDirectory();
        if (mainDir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(mainDir)).SetAssertNoDeleteOpenFile(true);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(mainDir, EnsureSaneIWCOnNightly(NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(NewLogMergePolicy(false, 2))));
        // start pooling readers
        IndexReader reader = DirectoryReader.Open(writer);
        reader.Dispose();
        int numThreads = TEST_NIGHTLY ? 4 : 2;
        int numIterations = TEST_NIGHTLY ? 2000 : 50;
        RunThread[] indexThreads = new RunThread[numThreads];
        for (int x = 0; x < indexThreads.Length; x++)
        {
            indexThreads[x] = new RunThread(x % 2, writer, numIterations);
            indexThreads[x].SetName("Thread " + x);
            indexThreads[x].Start();
        }

        foreach (RunThread thread in indexThreads)
        {
            thread.Join();
        }

        writer.Dispose();
        mainDir.Dispose();
        foreach (RunThread thread in indexThreads)
        {
            if (thread.failure != null)
            {
                throw new Exception("hit exception from " + thread, thread.failure);
            }
        }
    }

    public class RunThread : ThreadWrapper
    {
        internal int type;
        internal Org.Apache.Lucene.Index.IndexWriter writer;
        internal int numIterations;
        internal volatile Exception failure;
        internal int delCount = 0;
        internal int addCount = 0;
        internal readonly Random r = new Random(Random().NextLong());
        public RunThread(int type, Org.Apache.Lucene.Index.IndexWriter writer, int numIterations)
        {
            this.type = type;
            this.writer = writer;
            this.numIterations = numIterations;
        }

        public virtual void Run()
        {
            try
            {
                for (int iter = 0; iter < numIterations; iter++)
                {
                    // int n = random.nextInt(2);
                    if (type == 0)
                    {
                        int i = this.pclass.seq.AddAndGet(1);
                        Org.Apache.Lucene.Document.Document doc = DocHelper.CreateDocument(i, "index1", 10);
                        writer.AddDocument(doc);
                        addCount++;
                    }
                    else if (type == 1)
                    {
                        // we may or may not delete because the term may not exist,
                        // however we're opening and closing the reader rapidly
                        IndexReader reader = DirectoryReader.Open(writer);
                        int id = r.NextInt(this.pclass.seq.IntValue());
                        Term term = new Term("id", Convert.ToString(id));
                        int count = TestIndexWriterReader.Count(term, reader);
                        writer.DeleteDocuments(term);
                        reader.Dispose();
                        delCount += count;
                    }
                }
            }
            catch (Exception ex)
            {
                ex.PrintStackTrace(System.@out);
                this.failure = ex;
                throw new Exception(ex);
            }
        }

        private readonly TestNRTReaderWithThreads pclass;
    }
}