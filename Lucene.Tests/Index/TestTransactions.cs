using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Index;
public class TestTransactions : LuceneTestCase
{
    private volatile bool doFail;
    private class RandomFailure : MockDirectoryWrapper.Failure
    {
        private readonly TestTransactions pclass;

        public RandomFailure(TestTransactions pclass)
        {
            this.pclass = pclass;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (this.pclass.doFail && Random().NextInt(10) <= 3)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println(Thread.CurrentThread.GetName() + " TEST: now fail on purpose");
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                throw new System.IO.IOException("now failing randomly but on purpose");
            }
        }
    }

    private abstract class TimedThread : ThreadWrapper
    {
        internal volatile bool failed;
        private static readonly int MAX_ITERATIONS = AtLeast(100);
        private readonly TimedThread[] allThreads;
        public abstract void DoWork();
        internal TimedThread(TimedThread[] threads)
        {
            this.allThreads = threads;
        }

        public override void Run()
        {
            try
            {
                int iterations = 0;
                do
                {
                    DummySystem.@out.Println(++iterations);
                    if (AnyErrors())
                        break;
                    DoWork();
                }
                while (iterations < MAX_ITERATIONS);
            }
            catch (Exception e)
            {
                DummySystem.@out.Println(Thread.CurrentThread + ": exc");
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
        internal readonly TestTransactions pclass;
        internal Lucene.Store.Directory dir1;
        internal Lucene.Store.Directory dir2;
        internal object @lock;
        internal int nextID;
        public IndexerThread(TestTransactions pclass, object @lock, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, TimedThread[] threads) : base(threads)
        {
            this.pclass = pclass;
            this.@lock = @lock;
            this.dir1 = dir1;
            this.dir2 = dir2;
        }

        public override void DoWork()
        {
            Lucene.Index.IndexWriter writer1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(3).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(2)));
            ((ConcurrentMergeScheduler)(writer1.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            // Intentionally use different params so flush/merge
            // happen @ different times
            Lucene.Index.IndexWriter writer2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(3)));
            ((ConcurrentMergeScheduler)(writer2.GetConfig().GetMergeScheduler())).SetSuppressExceptions();
            Update(writer1);
            Update(writer2);
            this.pclass.doFail = true;
            try
            {
                lock (@lock)
                {
                    try
                    {
                        writer1.PrepareCommit();
                    }
                    catch (Exception _)
                    {
                        // release resources
                        try
                        {
                            writer1.Rollback();
                        }
                        catch (Exception __)
                        {
                        }

                        try
                        {
                            writer2.Rollback();
                        }
                        catch (Exception __)
                        {
                        }

                        return;
                    }

                    try
                    {
                        writer2.PrepareCommit();
                    }
                    catch (Exception _)
                    {
                        // release resources
                        try
                        {
                            writer1.Rollback();
                        }
                        catch (Exception __)
                        {
                        }

                        try
                        {
                            writer2.Rollback();
                        }
                        catch (Exception __)
                        {
                        }

                        return;
                    }

                    writer1.Commit();
                    writer2.Commit();
                }
            }
            finally
            {
                this.pclass.doFail = false;
            }

            writer1.Dispose();
            writer2.Dispose();
        }

        public virtual void Update(Lucene.Index.IndexWriter writer)
        {
            // Add 10 docs:
            FieldType customType = new FieldType(StringField.TYPE_NOT_STORED);
            customType.SetStoreTermVectors(true);
            for (int j = 0; j < 10; j++)
            {
                Lucene.Document.Document d = new Lucene.Document.Document();
                int n = Random().NextInt();
                d.Add(NewField("id", Convert.ToString(nextID++), customType));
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
        internal Lucene.Store.Directory dir1;
        internal Lucene.Store.Directory dir2;
        internal object @lock;
        public SearcherThread(object @lock, Lucene.Store.Directory dir1, Lucene.Store.Directory dir2, TimedThread[] threads) : base(threads)
        {
            this.@lock = @lock;
            this.dir1 = dir1;
            this.dir2 = dir2;
        }

        public override void DoWork()
        {
            IndexReader r1 = null, r2 = null;
            lock (@lock)
            {
                try
                {
                    r1 = DirectoryReader.Open(dir1);
                    r2 = DirectoryReader.Open(dir2);
                }
                catch (Exception e)
                {
                    // can be rethrown as RuntimeException if it happens during a close listener
                    if (!e.GetMessage().Contains("on purpose"))
                    {
                        // Caught "on-purpose" IOException can be rethrown as CorruptSegmentInfoException
                        if (e is CorruptSegmentInfoException == false)
                        {
                            throw;
                        }
                    }

                    // release resources
                    IOUtils.CloseWhileHandlingException(r1, r2);
                    return;
                }
            }

            if (r1.NumDocs() != r2.NumDocs())
            {
                throw new Exception("doc counts differ: r1=" + r1.NumDocs() + " r2=" + r2.NumDocs());
            }

            IOUtils.CloseWhileHandlingException(r1, r2);
        }
    }

    public virtual void InitIndex(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        for (int j = 0; j < 7; j++)
        {
            Lucene.Document.Document d = new Lucene.Document.Document();
            int n = Random().NextInt();
            d.Add(NewTextField("contents", English.IntToEnglish(n), Field.Store.NO));
            writer.AddDocument(d);
        }

        writer.Dispose();
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void DoTestTransactions()
    {
        // we cant use non-ramdir on windows, because this test needs to double-write.
        MockDirectoryWrapper dir1 = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        MockDirectoryWrapper dir2 = new MockDirectoryWrapper(Random(), new ByteBuffersDirectory());
        dir1.FailOn(new RandomFailure(this));
        dir2.FailOn(new RandomFailure(this));
        dir1.SetFailOnOpenInput(false);
        dir2.SetFailOnOpenInput(false);
        // We throw exceptions in deleteFile, which creates
        // leftover files:
        dir1.SetAssertNoUnrefencedFilesOnClose(false);
        dir2.SetAssertNoUnrefencedFilesOnClose(false);
        InitIndex(dir1);
        InitIndex(dir2);
        TimedThread[] threads = new TimedThread[3];
        int numThread = 0;
        IndexerThread indexerThread = new IndexerThread(this, this, dir1, dir2, threads);
        threads[numThread++] = indexerThread;
        indexerThread.Start();
        SearcherThread searcherThread1 = new SearcherThread(this, dir1, dir2, threads);
        threads[numThread++] = searcherThread1;
        searcherThread1.Start();
        SearcherThread searcherThread2 = new SearcherThread(this, dir1, dir2, threads);
        threads[numThread++] = searcherThread2;
        searcherThread2.Start();
        for (int i = 0; i < numThread; i++)
            threads[i].Join();
        for (int i = 0; i < numThread; i++)
            AssertTrue(!threads[i].failed);
        dir1.Dispose();
        dir2.Dispose();
    }
}