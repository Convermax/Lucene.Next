using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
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
using static Xunit.Sdk.TestOptionsNames;

namespace Lucene.Search;
public class TestTaskExecutor : LuceneTestCase, IDisposable
{
    private static ExecutorService executorService;
    public TestTaskExecutor()
    {
        executorService = Executors.NewFixedThreadPool(1, new NamedThreadFactory(typeof(TestTaskExecutor).GetSimpleName()));
    }

    public override void Dispose()
    {
        base.Dispose();
        executorService.Shutdown();
    }

    public virtual void TestUnwrapIOExceptionFromExecutionException()
    {
        TaskExecutor taskExecutor = new TaskExecutor(executorService);
        System.IO.IOException ioException = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => taskExecutor.InvokeAll(Collections.SingletonList<Callable<object>>((() =>
        {
            throw new System.IO.IOException("io exception");
        })))));
        AssertEquals("io exception", ioException.GetMessage());
    }

    public virtual void TestUnwrapRuntimeExceptionFromExecutionException()
    {
        TaskExecutor taskExecutor = new TaskExecutor(executorService);
        Exception runtimeException = ExpectThrows<Exception>(typeof(Exception), (() => taskExecutor.InvokeAll(Collections.SingletonList<Callable<object>>((() =>
        {
            throw new Exception("runtime");
        })))));
        AssertEquals("runtime", runtimeException.GetMessage());
        AssertNull(runtimeException.GetCause());
    }

    public virtual void TestUnwrapErrorFromExecutionException()
    {
        TaskExecutor taskExecutor = new TaskExecutor(executorService);
        OutOfMemoryException outOfMemoryError = ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), (() => taskExecutor.InvokeAll(Collections.SingletonList<Callable<object>>((() =>
        {
            throw new OutOfMemoryException("oom");
        })))));
        AssertEquals("oom", outOfMemoryError.GetMessage());
        AssertNull(outOfMemoryError.GetCause());
    }

    public virtual void TestUnwrappedExceptions()
    {
        TaskExecutor taskExecutor = new TaskExecutor(executorService);
        Exception runtimeException = ExpectThrows<Exception>(typeof(Exception), (() => taskExecutor.InvokeAll(Collections.SingletonList<Callable<object>>((() =>
        {
            throw new Exception("exc");
        })))));
        AssertEquals("exc", runtimeException.GetCause().GetMessage());
    }

    public virtual void TestInvokeAllFromTaskDoesNotDeadlockSameSearcher()
    {
        DoTestInvokeAllFromTaskDoesNotDeadlockSameSearcher(executorService);
        DoTestInvokeAllFromTaskDoesNotDeadlockSameSearcher(WrapperUtils.Create((Runnable v) => v()));
        executorService.Submit<Func<object>>((() =>
        {
            DoTestInvokeAllFromTaskDoesNotDeadlockSameSearcher(executorService);
            return null;
        })).Get();
    }

    private static void DoTestInvokeAllFromTaskDoesNotDeadlockSameSearcher(Executor executor)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < 500; i++)
            {
                iw.AddDocument(new Lucene.Document.Document());
            }

            using (Lucene.Index.DirectoryReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new AnonymousIndexSearcher(reader, executor);
                searcher.Search(MatchAllDocsQuery.INSTANCE, new AnonymousCollectorManager(searcher));
            }
        }
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public AnonymousIndexSearcher(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return Slices(leaves, 1, 1, false);
        }
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        private IndexSearcher searcher;

        public AnonymousLeafCollector(IndexSearcher searcher)
        {
            this.searcher = searcher;
        }

        public void SetScorer(Scorable scorer)
        {
            searcher.GetTaskExecutor().InvokeAll(Collections.SingletonList<Callable<object>>((() =>
            {
                // make sure that we don't miss disabling concurrency one
                // level deeper
                searcher.GetTaskExecutor().InvokeAll(Collections.SingletonList<Callable<object>>((() => null)));
                return null;
            })));
        }

        public void Collect(int doc)
        {
        }
    }

    private sealed class AnonymousCollector : Collector
    {
        private IndexSearcher searcher;

        public AnonymousCollector(IndexSearcher searcher)
        {
            this.searcher = searcher;
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector(searcher);
        }

        public ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<Collector, DummyVoid>
    {
        private IndexSearcher searcher;

        public AnonymousCollectorManager(IndexSearcher searcher)
        {
            this.searcher = searcher;
        }

        public Collector NewCollector()
        {
            return new AnonymousCollector(searcher);
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }

    public virtual void TestInvokeAllFromTaskDoesNotDeadlockMultipleSearchers()
    {
        DoTestInvokeAllFromTaskDoesNotDeadlockMultipleSearchers(executorService);
        DoTestInvokeAllFromTaskDoesNotDeadlockMultipleSearchers(WrapperUtils.Create((Runnable v) => v()));
        executorService.Submit<Func<object>>((() =>
        {
            DoTestInvokeAllFromTaskDoesNotDeadlockMultipleSearchers(executorService);
            return null;
        })).Get();
    }

    private static void DoTestInvokeAllFromTaskDoesNotDeadlockMultipleSearchers(Executor executor)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < 500; i++)
            {
                iw.AddDocument(new Lucene.Document.Document());
            }

            using (Lucene.Index.DirectoryReader reader = iw.GetReader())
            {
                IndexSearcher searcher = new AnonymousIndexSearcher1(reader, executor);
                searcher.Search(MatchAllDocsQuery.INSTANCE, new AnonymousCollectorManager1(reader, executor));
            }
        }
    }

    private sealed class AnonymousIndexSearcher1 : IndexSearcher
    {
        public AnonymousIndexSearcher1(IndexReader r, Executor executor) : base(r, executor)
        {
        }

        protected override LeafSlice[] Slices(IList<LeafReaderContext> leaves)
        {
            return Slices(leaves, 1, 1, false);
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        private DirectoryReader reader;
        private Executor executor;

        public AnonymousLeafCollector1(DirectoryReader reader, Executor executor)
        {
            this.reader = reader;
            this.executor = executor;
        }

        public void SetScorer(Scorable scorer)
        {
            // the thread local used to prevent deadlock is static, so while each
            // searcher has its own
            // TaskExecutor, the safeguard is shared among all the searchers that get
            // the same executor
            IndexSearcher indexSearcher = new IndexSearcher(reader, executor);
            indexSearcher.GetTaskExecutor().InvokeAll(Collections.SingletonList<Callable<object>>((() => null)));
        }

        public void Collect(int doc)
        {
        }
    }

    private sealed class AnonymousCollector1 : Collector
    {
        private DirectoryReader reader;
        private Executor executor;

        public AnonymousCollector1(DirectoryReader reader, Executor executor)
        {
            this.reader = reader;
            this.executor = executor;
        }

        public LeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return new AnonymousLeafCollector1(reader, executor);
        }

        public ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    private sealed class AnonymousCollectorManager1 : CollectorManager<Collector, DummyVoid>
    {
        private DirectoryReader reader;
        private Executor executor;

        public AnonymousCollectorManager1(DirectoryReader reader, Executor executor)
        {
            this.reader = reader;
            this.executor = executor;
        }

        public Collector NewCollector()
        {
            return new AnonymousCollector1(reader, executor);
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }

    public virtual void TestInvokeAllDoesNotLeaveTasksBehind()
    {
        AtomicInt32 tasksStarted = new AtomicInt32(0);
        TaskExecutor taskExecutor = new TaskExecutor(WrapperUtils.Create((command) =>
        {
            tasksStarted.IncrementAndGet();
            command();
        }));
        AtomicInt32 tasksExecuted = new AtomicInt32(0);
        IList<Callable<DummyVoid>> callables = new List<Callable<DummyVoid>>();
        callables.Add((() =>
        {
            tasksExecuted.IncrementAndGet();
            throw new Exception();
        }));
        int tasksWithNormalExit = 99;
        for (int i = 0; i < tasksWithNormalExit; i++)
        {
            callables.Add((Callable<DummyVoid>)(() =>
            {
                throw new System.InvalidOperationException("must not be called since the first task failing cancels all subsequent tasks");
            }));
        }

        ExpectThrows<Exception>(typeof(Exception), (() => taskExecutor.InvokeAll(callables)));
        AssertEquals(1, tasksExecuted.Get());
        // the callables are technically all run, but the cancelled ones will be no-op
        AssertEquals(tasksWithNormalExit, tasksStarted.Get());
    }

    /// <summary>
    /// Ensures that all invokeAll catches all exceptions thrown by Callables and adds subsequent ones
    /// as suppressed exceptions to the first one caught.
    /// </summary>
    public virtual void TestInvokeAllCatchesMultipleExceptions()
    {
        // this test requires multiple threads, while all the other tests in this class rely on a single
        // threaded executor
        ExecutorService multiThreadedExecutor = Executors.NewFixedThreadPool(2, new NamedThreadFactory(typeof(TestTaskExecutor).GetSimpleName()));
        try
        {
            TaskExecutor taskExecutor = new TaskExecutor(multiThreadedExecutor);
            IList<Callable<DummyVoid>> callables = new List<Callable<DummyVoid>>();
            // if we have multiple threads, make sure both are started before an exception is thrown,
            // otherwise there may or may not be a suppressed exception
            CountDownLatch latchA = new CountDownLatch(1);
            CountDownLatch latchB = new CountDownLatch(1);
            callables.Add((() =>
            {
                latchA.CountDown();
                latchB.Await();
                throw new Exception("exception A");
            }));
            callables.Add((Callable<DummyVoid>)(() =>
            {
                latchB.CountDown();
                latchA.Await();
                throw new System.InvalidOperationException("exception B");
            }));
            Exception exc = ExpectThrows<Exception>(typeof(Exception), (() => taskExecutor.InvokeAll(callables)));
            Exception[] suppressed = exc.GetSuppressed();
            AssertEquals(1, suppressed.Length);
            if (exc.GetMessage().Equals("exception A"))
            {
                AssertEquals("exception B", suppressed[0].GetMessage());
            }
            else
            {
                AssertEquals("exception A", suppressed[0].GetMessage());
                AssertEquals("exception B", exc.GetMessage());
            }
        }
        finally
        {
            TestUtil.ShutdownExecutorService(multiThreadedExecutor);
        }
    }

    public virtual void TestCancelTasksOnException()
    {
        TaskExecutor taskExecutor = new TaskExecutor(WrapperUtils.Create((Runnable v) => v()));
        int numTasks = Random().NextInt(10, 50);
        int throwingTask = Random().NextInt(numTasks);
        bool error = Random().NextBoolean();
        IList<Callable<DummyVoid>> tasks = new List<Callable<DummyVoid>>(numTasks);
        AtomicInt32 executedTasks = new AtomicInt32(0);
        for (int i = 0; i < numTasks; i++)
        {
            int index = i;
            tasks.Add((Callable<DummyVoid>)(() =>
            {
                if (index == throwingTask)
                {
                    if (error)
                    {
                        throw new OutOfMemoryException();
                    }
                    else
                    {
                        throw new Exception();
                    }
                }

                if (index > throwingTask)
                {
                    // with a single thread we are sure that the last task to run is the one that throws,
                    // following ones must not run
                    throw new System.InvalidOperationException("task should not have started");
                }

                executedTasks.IncrementAndGet();
                return null;
            }));
        }

        Exception throwable;
        if (error)
        {
            throwable = ExpectThrows<OutOfMemoryException>(typeof(OutOfMemoryException), (() => taskExecutor.InvokeAll(tasks)));
        }
        else
        {
            throwable = ExpectThrows<Exception>(typeof(Exception), (() => taskExecutor.InvokeAll(tasks)));
        }

        AssertEquals(0, throwable.GetSuppressed().Length);
        AssertEquals(throwingTask, executedTasks.Get());
    }

    public virtual void TestTaskRejectionDoesNotFailExecution()
    {
        using (ThreadPoolExecutor threadPoolExecutor = new ThreadPoolExecutor(1, 1, 0L, TimeUnit.MILLISECONDS, new ArrayBlockingQueue(1), new NamedThreadFactory("TestTaskExecutor")))
        {
            // enough tasks to cause queuing and rejections on the executor
            int taskCount = 1000;
            List<Callable<DummyVoid>> callables = new List<Callable<DummyVoid>>(taskCount);
            AtomicInt32 executedTasks = new AtomicInt32(0);
            for (int i = 0; i < taskCount; i++)
            {
                callables.Add((() =>
                {
                    executedTasks.IncrementAndGet();
                    return null;
                }));
            }

            TaskExecutor taskExecutor = new TaskExecutor(threadPoolExecutor);
            var res = taskExecutor.InvokeAll(callables);
            AssertEquals(taskCount, res.Count);
            AssertEquals(taskCount, executedTasks.Get());
        }
    }
}