using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Tests.Store;

public abstract class BaseLockFactoryTestCase : LuceneTestCase
{
    /// <summary>
    /// Subclass returns the Directory to be tested; if it's an FS-based directory it should point to
    /// the specified path, else it can ignore it.
    /// </summary>
    protected abstract Directory GetDirectory(FileSystemInfo path);
    /// <summary>
    /// Test obtaining and releasing locks, checking validity
    /// </summary>
    public virtual void TestBasics()
    {
        FileSystemInfo tempPath = CreateTempDir();
        Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        // shouldn't be able to get the lock twice
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), (() =>
        {
            dir.ObtainLock("commit");
        }));
        l.Dispose();
        // Make sure we can obtain first one again:
        l = dir.ObtainLock("commit");
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test closing locks twice
    /// </summary>
    public virtual void TestDoubleClose()
    {
        FileSystemInfo tempPath = CreateTempDir();
        Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        l.Dispose();
        // close again, should be no exception
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test ensureValid returns true after acquire
    /// </summary>
    public virtual void TestValidAfterAcquire()
    {
        FileSystemInfo tempPath = CreateTempDir();
        Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        // no exception
        l.EnsureValid();
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test ensureValid throws exception after close
    /// </summary>
    public virtual void TestInvalidAfterClose()
    {
        FileSystemInfo tempPath = CreateTempDir();
        Directory dir = GetDirectory(tempPath);
        Lucene.Store.Lock l = dir.ObtainLock("commit");
        l.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            l.EnsureValid();
        }));
        dir.Dispose();
    }

    public virtual void TestObtainConcurrently()
    {
        FileSystemInfo tempPath = CreateTempDir();
        Directory directory = GetDirectory(tempPath);
        AtomicBoolean running = new AtomicBoolean(true);
        AtomicInt32 atomicCounter = new AtomicInt32(0);
        System.Threading.Lock assertingLock = new System.Threading.Lock();
        int numThreads = 2 + Random().NextInt(10);
        int runs = AtLeast(1000);
        CyclicBarrier barrier = new CyclicBarrier(numThreads);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(barrier, running, directory, assertingLock, atomicCounter, runs);
            threads[i].Start();
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        directory.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                barrier.Await();
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }

            while (running.Get())
            {
                try
                {
                    using (Lucene.Store.Lock @lock = directory.ObtainLock("foo.lock"))
                    {
                        //AssertFalse(assertingLock.IsLocked());
                        if (assertingLock.TryLock())
                        {
                            assertingLock.Unlock();
                        }
                        else
                        {
                            Fail();
                        }

                        // stupid compiler
                        if (Asserts.Enabled && !(@lock != null))
                            throw new InvalidOperationException("@lock!=null");
                    }
                }
                catch (IOException _)
                {
                }

                if (atomicCounter.IncrementAndGet() > runs)
                {
                    running.Set(false);
                }
            }
        }

        private readonly CyclicBarrier barrier;
        private readonly AtomicBoolean running;
        private readonly Directory directory;
        private readonly System.Threading.Lock assertingLock;
        private readonly AtomicInt32 atomicCounter;
        private readonly int runs;
        public AnonymousThreadWrapper(CyclicBarrier barrier, AtomicBoolean running, Directory directory, System.Threading.Lock assertingLock, AtomicInt32 atomicCounter, int runs)
        {
            this.barrier = barrier;
            this.running = running;
            this.directory = directory;
            this.assertingLock = assertingLock;
            this.atomicCounter = atomicCounter;
            this.runs = runs;
        }
    }

    // Verify: do stress test, by opening IndexReaders and
    // IndexWriters over & over in 2 threads and making sure
    // no unexpected exceptions are raised:
    public virtual void TestStressLocks()
    {
        FileSystemInfo tempPath = CreateTempDir();
        AssumeFalse("cannot handle buggy Files.delete", TestUtil.HasWindowsFS(tempPath));
        Directory dir = GetDirectory(tempPath);
        // First create a 1 doc index:
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        AddDoc(w);
        w.Dispose();
        int numIterations = AtLeast(20);
        WriterThread writer = new WriterThread(this, numIterations, dir);
        SearcherThread searcher = new SearcherThread(numIterations, dir);
        writer.Start();
        searcher.Start();
        writer.Join();
        searcher.Join();
        AssertTrue("IndexWriter hit unexpected exceptions", !writer.hitException);
        AssertTrue("IndexSearcher hit unexpected exceptions", !searcher.hitException);
        dir.Dispose();
    }

    private void AddDoc(IndexWriter writer)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        writer.AddDocument(doc);
    }

    private class WriterThread : ThreadWrapper
    {
        private Directory dir;
        private int numIteration;
        public bool hitException = false;
        public WriterThread(BaseLockFactoryTestCase pclass, int numIteration, Directory dir)
        {
            this.pclass = pclass;
            this.numIteration = numIteration;
            this.dir = dir;
        }

        private string ToString(MemoryStream baos)
        {
            try
            {
                return baos.ToString(Encoding.UTF8);
            }
            catch (UnsupportedEncodingException uee)
            {
                // shouldn't happen
                throw new Exception(nameof(UnsupportedEncodingException), uee);
            }
        }

        public override void Run()
        {
            IndexWriter writer = null;
            MemoryStream baos = new MemoryStream();
            for (int i = 0; i < this.numIteration; i++)
            {
                if (VERBOSE)
                {
                    JavaSystem.@out.Println("TEST: WriterThread iter=" + i);
                }

                IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
                // We only print the IW infoStream output on exc, below:
                StreamWriter printStream;
                try
                {
                    printStream = new StreamWriter(baos, Encoding.UTF8);
                    printStream.AutoFlush = true;
                }
                catch (UnsupportedEncodingException uee)
                {
                    // shouldn't happen
                    throw new Exception(nameof(UnsupportedEncodingException), uee);
                }

                iwc.SetInfoStream(new PrintStreamInfoStream(printStream));
                printStream.Println("\nTEST: WriterThread iter=" + i);
                iwc.SetOpenMode(OpenMode.APPEND);
                try
                {
                    writer = new IndexWriter(dir, iwc);
                }
                catch (Exception t)
                {
                    if (Constants.WINDOWS && t is AccessDeniedException)
                    {
                        // LUCENE-6684: suppress this: on Windows, a file in the curious "pending delete" state
                        // can
                        // cause this exc on IW init, where one thread/process deleted an old
                        // segments_N, but the delete hasn't finished yet because other threads/processes
                        // still have it open
                        printStream.Println("TEST: AccessDeniedException on init writer");
                        t.PrintStackTrace(printStream);
                    }
                    else
                    {
                        hitException = true;
                        JavaSystem.@out.Println("Stress Test Index Writer: creation hit unexpected exception: " + t.ToString());
                        t.PrintStackTrace(JavaSystem.@out);
                        JavaSystem.@out.Println(ToString(baos));
                    }

                    break;
                }

                try
                {
                    this.pclass.AddDoc(writer);
                }
                catch (Exception t)
                {
                    hitException = true;
                    JavaSystem.@out.Println("Stress Test Index Writer: addDoc hit unexpected exception: " + t.ToString());
                    t.PrintStackTrace(JavaSystem.@out);
                    JavaSystem.@out.Println(ToString(baos));
                    break;
                }

                try
                {
                    writer.Dispose();
                }
                catch (Exception t)
                {
                    hitException = true;
                    JavaSystem.@out.Println("Stress Test Index Writer: close hit unexpected exception: " + t.ToString());
                    t.PrintStackTrace(JavaSystem.@out);
                    JavaSystem.@out.Println(ToString(baos));
                    break;
                }
            }
        }

        private readonly BaseLockFactoryTestCase pclass;
    }

    private class SearcherThread : ThreadWrapper
    {
        private Directory dir;
        private int numIteration;
        public bool hitException = false;
        public SearcherThread(int numIteration, Directory dir)
        {
            this.numIteration = numIteration;
            this.dir = dir;
        }

        public override void Run()
        {
            IndexReader reader = null;
            IndexSearcher searcher = null;
            Query query = new TermQuery(new Term("content", "aaa"));
            for (int i = 0; i < this.numIteration; i++)
            {
                try
                {
                    reader = DirectoryReader.Open(dir);
                    searcher = NewSearcher(reader);
                }
                catch (Exception e)
                {
                    hitException = true;
                    JavaSystem.@out.Println("Stress Test Index Searcher: create hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(JavaSystem.@out);
                    break;
                }

                try
                {
                    searcher.Search(query, 1000);
                }
                catch (IOException e)
                {
                    hitException = true;
                    JavaSystem.@out.Println("Stress Test Index Searcher: search hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(JavaSystem.@out);
                    break;
                }

                // System.out.println(hits.length() + " total results");
                try
                {
                    reader.Dispose();
                }
                catch (IOException e)
                {
                    hitException = true;
                    JavaSystem.@out.Println("Stress Test Index Searcher: close hit unexpected exception: " + e.ToString());
                    e.PrintStackTrace(JavaSystem.@out);
                    break;
                }
            }
        }
    }
}
