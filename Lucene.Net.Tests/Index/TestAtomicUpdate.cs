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
public class TestAtomicUpdate : LuceneTestCase
{
    private abstract class TimedThread : ThreadWrapper
    {
        internal int numIterations;
        internal volatile Exception failure;
        public abstract void DoWork(int currentIteration);
        internal TimedThread(int numIterations)
        {
            this.numIterations = numIterations;
        }

        public virtual void Run()
        {
            try
            {
                for (int count = 0; count < numIterations; count++)
                {
                    DoWork(count);
                }
            }
            catch (Exception e)
            {
                failure = e;
                e.PrintStackTrace(System.@out);
                throw new Exception(e);
            }
        }
    }

    private class IndexerThread : TimedThread
    {
        internal Org.Apache.Lucene.Index.IndexWriter writer;
        public IndexerThread(Org.Apache.Lucene.Index.IndexWriter writer, int numIterations) : base(numIterations)
        {
            this.writer = writer;
        }

        public override void DoWork(int currentIteration)
        {
            // Update all 100 docs...
            for (int i = 0; i < 100; i++)
            {
                Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
                d.Add(NewStringField("id", Convert.ToString(i), Field.Store.YES));
                d.Add(NewTextField("contents", English.IntToEnglish(i + 10 * currentIteration), Field.Store.NO));
                d.Add(new IntPoint("doc", i));
                d.Add(new IntPoint("doc2d", i, i));
                writer.UpdateDocument(new Term("id", Convert.ToString(i)), d);
            }
        }
    }

    private class SearcherThread : TimedThread
    {
        private Org.Apache.Lucene.Store.Directory directory;
        public SearcherThread(Org.Apache.Lucene.Store.Directory directory, int numIterations) : base(numIterations)
        {
            this.directory = directory;
        }

        public override void DoWork(int currentIteration)
        {
            IndexReader r = DirectoryReader.Open(directory);
            AssertEquals(100, r.NumDocs());
            r.Dispose();
        }
    }

    /*
     * Run N indexer and N searchers against single index as
     * stress test.
     */
    public virtual void RunTest(Org.Apache.Lucene.Store.Directory directory)
    {
        int indexThreads = TEST_NIGHTLY ? 2 : 1;
        int searchThreads = TEST_NIGHTLY ? 2 : 1;
        int indexIterations = TEST_NIGHTLY ? 10 : 1;
        int searchIterations = TEST_NIGHTLY ? 10 : 1;
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(7);
        ((TieredMergePolicy)(conf.GetMergePolicy())).SetMaxMergeAtOnce(3);
        Org.Apache.Lucene.Index.IndexWriter writer = RandomIndexWriter.MockIndexWriter(directory, conf, Random());
        // Establish a base index of 100 docs:
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(NewStringField("id", Convert.ToString(i), Field.Store.YES));
            d.Add(NewTextField("contents", English.IntToEnglish(i), Field.Store.NO));
            if ((i - 1) % 7 == 0)
            {
                writer.Commit();
            }

            writer.AddDocument(d);
        }

        writer.Commit();
        IndexReader r = DirectoryReader.Open(directory);
        AssertEquals(100, r.NumDocs());
        r.Dispose();
        IList<TimedThread> threads = new List();
        for (int i = 0; i < indexThreads; i++)
        {
            threads.Add(new IndexerThread(writer, indexIterations));
        }

        for (int i = 0; i < searchThreads; i++)
        {
            threads.Add(new SearcherThread(directory, searchIterations));
        }

        foreach (TimedThread thread in threads)
        {
            thread.Start();
        }

        foreach (TimedThread thread in threads)
        {
            thread.Join();
        }

        writer.Dispose();
        foreach (TimedThread thread in threads)
        {
            if (thread.failure != null)
            {
                throw new Exception("hit exception from " + thread, thread.failure);
            }
        }
    }

    /* */
    public virtual void TestAtomicUpdates()
    {
        Org.Apache.Lucene.Store.Directory directory;
        // run against a random directory.
        directory = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        RunTest(directory);
        directory.Dispose();
        // then against an FSDirectory.
        System.IO.DirectoryInfo dirPath = CreateTempDir("lucene.test.atomic");
        directory = NewFSDirectory(dirPath);
        RunTest(directory);
        directory.Dispose();
    }
}