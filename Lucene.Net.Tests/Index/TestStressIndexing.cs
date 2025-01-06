using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestStressIndexing : LuceneTestCase
{
    private abstract class TimedThread : ThreadWrapper
    {
        internal volatile bool failed;
        private static readonly int RUN_ITERATIONS = TEST_NIGHTLY ? AtLeast(100) : AtLeast(20);
        private readonly TimedThread[] allThreads;
        public abstract void DoWork();
        internal TimedThread(TimedThread[] threads)
        {
            this.allThreads = threads;
        }

        public virtual void Run()
        {
            int iterations = 0;
            try
            {
                do
                {
                    if (AnyErrors())
                        break;
                    DoWork();
                }
                while (++iterations < RUN_ITERATIONS);
            }
            catch (Exception e)
            {
                DummySystem.@out.Println(Thread.CurrentThread() + ": exc");
                e.PrintStackTrace(DummySystem.@out);
                failed = true;
            }
        }

        private bool AnyErrors()
        {
            foreach (TimedThread thread in allThreads)
            {
                if (thread != null && thread.failed)
                    return true;
            }

            return false;
        }
    }

    private class IndexerThread : TimedThread
    {
        internal Lucene.Index.IndexWriter writer;
        internal int nextID;
        public IndexerThread(Lucene.Index.IndexWriter writer, TimedThread[] threads) : base(threads)
        {
            this.writer = writer;
        }

        public override void DoWork()
        {
            // Add 10 docs:
            for (int j = 0; j < 10; j++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
                int n = Random().NextInt();
                d.Add(NewStringField("id", Convert.ToString(nextID++), Field.Store.YES));
                d.Add(NewTextField("contents", English.IntToEnglish(n), Field.Store.NO));
                writer.AddDocument(d);
            }

            // Delete 5 docs:
            int deleteID = nextID - 1;
            for (int j = 0; j < 5; j++)
            {
                writer.DeleteDocuments(new Term("id", "" + deleteID));
                deleteID -= 2;
            }
        }
    }

    private class SearcherThread : TimedThread
    {
        private readonly Lucene.Store.Directory directory;
        public SearcherThread(Lucene.Store.Directory directory, TimedThread[] threads) : base(threads)
        {
            this.directory = directory;
        }

        public override void DoWork()
        {
            for (int i = 0; i < 100; i++)
            {
                IndexReader ir = DirectoryReader.Open(directory);
                NewSearcher(ir);
                ir.Dispose();
            }
        }
    }

    /*
     Run one indexer and 2 searchers against single index as
     stress test.
     */
    public virtual void RunStressTest(Lucene.Store.Directory directory, MergeScheduler mergeScheduler)
    {
        Lucene.Index.IndexWriter modifier = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(10).SetMergeScheduler(mergeScheduler));
        modifier.Commit();
        TimedThread[] threads = new TimedThread[4];
        int numThread = 0;
        // One modifier that writes 10 docs then removes 5, over
        // and over:
        IndexerThread indexerThread = new IndexerThread(modifier, threads);
        threads[numThread++] = indexerThread;
        indexerThread.Start();
        IndexerThread indexerThread2 = new IndexerThread(modifier, threads);
        threads[numThread++] = indexerThread2;
        indexerThread2.Start();
        // Two searchers that constantly just re-instantiate the
        // searcher:
        SearcherThread searcherThread1 = new SearcherThread(directory, threads);
        threads[numThread++] = searcherThread1;
        searcherThread1.Start();
        SearcherThread searcherThread2 = new SearcherThread(directory, threads);
        threads[numThread++] = searcherThread2;
        searcherThread2.Start();
        for (int i = 0; i < numThread; i++)
            threads[i].Join();
        modifier.Dispose();
        for (int i = 0; i < numThread; i++)
            AssertFalse(threads[i].failed); // System.out.println("    Writer: " + indexerThread.count + " iterations");
    // System.out.println("Searcher 1: " + searcherThread1.count + " searchers created");
    // System.out.println("Searcher 2: " + searcherThread2.count + " searchers created");
    }

    /* TODO: incredibly slow */
    [Nightly]
    public virtual void TestStressIndexAndSearching()
    {
        Lucene.Store.Directory directory;
        if (TEST_NIGHTLY)
        {
            directory = NewMaybeVirusCheckingDirectory();
        }
        else
        {
            directory = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        }

        if (directory is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(directory)).SetAssertNoUnrefencedFilesOnClose(true);
        }

        RunStressTest(directory, new ConcurrentMergeScheduler());
        directory.Dispose();
    }
}