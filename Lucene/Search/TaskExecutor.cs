using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Executor wrapper responsible for the execution of concurrent tasks. Used to parallelize search
/// across segments as well as query rewrite in some cases. Exposes a single <c>InvokeAll(ICollection)</c> method that takes a collection of <see cref="Callable{T}"/>s and executes them
/// concurrently. Once all but one task have been submitted to the executor, it tries to run as many
/// tasks as possible on the calling thread, then waits for all tasks that have been executed in
/// parallel on the executor to be completed and then returns a list with the obtained results.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class TaskExecutor
{
    private readonly Executor executor;
    /// <summary>
    /// Creates a TaskExecutor instance
    /// </summary>
    /// <param name = "executor">the executor to be used for running tasks concurrently</param>
    public TaskExecutor(Executor executor)
    {
        Objects.RequireNonNull(executor, "Executor is null");
        this.executor = WrapperUtils.Create((r) =>
        {
            try
            {
                executor.Execute(r);
            }
            catch (RejectedExecutionException)
            {
                // execute directly on the current thread in case of rejection to ensure a rejecting
                // executor only reduces parallelism and does not
                // result in failure
                r();
            }
        });
    }

    /// <summary>
    /// Execute all the callables provided as an argument, wait for them to complete and return the
    /// obtained results. If an exception is thrown by more than one callable, the subsequent ones will
    /// be added as suppressed exceptions to the first one that was caught. Additionally, if one task
    /// throws an exception, all other tasks from the same group are cancelled, to avoid needless
    /// computation as their results would not be exposed anyways.
    /// </summary>
    /// <param name="callables">the callables to execute</param>
    /// <returns>a list containing the results from the tasks execution</returns>
    /// <remarks>"&gt;the return type of the task execution</remarks>
    public IList<T> InvokeAll<T>(ICollection<Callable<T>> callables)
    {
        List<RunnableFuture<T>> futures = new List<RunnableFuture<T>>(callables.Count);
        foreach (Callable<T> callable in callables)
        {
            futures.Add(new Task<T>(callable, futures));
        }

        int count = futures.Count;
        // taskId provides the first index of an un-executed task in #futures
        AtomicInt32 taskId = new AtomicInt32(0);
        // we fork execution count - 1 tasks to execute at least one task on the current thread to
        // minimize needless forking and blocking of the current thread
        if (count > 1)
        {
            Runnable work = () =>
            {
                int id = taskId.GetAndIncrement();
                if (id < count)
                {
                    futures[id].Run();
                }
            };
            for (int j = 0; j < count - 1; j++)
            {
                executor.Execute(work);
            }
        }

        // try to execute as many tasks as possible on the current thread to minimize context
        // switching in case of long running concurrent
        // tasks as well as dead-locking if the current thread is part of #executor for executors that
        // have limited or no parallelism
        int id;
        while ((id = taskId.GetAndIncrement()) < count)
        {
            futures[id].Run();
            if (id >= count - 1)
            {
                // save redundant CAS in case this was the last task
                break;
            }
        }

        return CollectResults(futures);
    }

    private static IList<T> CollectResults<T>(IList<RunnableFuture<T>> futures)
    {
        Exception exc = null;
        IList<T> results = new List<T>(futures.Count);
        foreach (IFuture<T> future in futures)
        {
            try
            {
                results.Add(future.Get());
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                exc = IOUtils.UseOrSuppress(exc, new Lucene.Util.ThreadInterruptedException(e));
            }
            catch (ExecutionException e)
            {
                exc = IOUtils.UseOrSuppress(exc, e.GetCause());
            }
        }

        if (Asserts.Enabled && !AssertAllFuturesCompleted<RunnableFuture<T>, T>(futures))
            throw new InvalidOperationException("Some tasks are still running?");
        if (exc != null)
        {
            throw IOUtils.RethrowAlways(exc);
        }

        return results;
    }

    public override string ToString()
    {
        return "TaskExecutor(" + "executor=" + executor + ')';
    }

    private static bool AssertAllFuturesCompleted<T, K>(IEnumerable<T> futures)
        where T : RunnableFuture<K>
    {
        foreach (T future in futures)
        {
            if (future.IsDone() == false)
            {
                return false;
            }
        }

        return true;
    }

    private static void CancelAll<T>(IEnumerable<IFuture<T>> futures)
    {
        foreach (IFuture<T> future in futures)
        {
            future.Cancel(false);
        }
    }

    private class Task<T> : FutureTask<T>
    {
        private readonly AtomicBoolean startedOrCancelled = new AtomicBoolean(false);
        private readonly IReadOnlyCollection<IFuture<T>> futures;
        public Task(Callable<T> callable, IReadOnlyCollection<IFuture<T>> futures) : base(callable)
        {
            this.futures = futures;
        }

        public override void Run()
        {
            if (startedOrCancelled.CompareAndSet(false, true))
            {
                base.Run();
            }
        }

        protected override void SetException(Exception t)
        {
            base.SetException(t);
            CancelAll(futures);
        }

        public override bool Cancel(bool mayInterruptIfRunning)
        {
            if (Asserts.Enabled && !(mayInterruptIfRunning == false))
                throw new InvalidOperationException("cancelling tasks that are running is not supported");
            /*
             Future#get (called in #collectResults) throws CancellationException when invoked against a running task that has been cancelled but
             leaves the task running. We rather want to make sure that invokeAll does not leave any running tasks behind when it returns.
             Overriding cancel ensures that tasks that are already started will complete normally once cancelled, and Future#get will
             wait for them to finish instead of throwing CancellationException. A cleaner way would have been to override FutureTask#get and
             make it wait for cancelled tasks, but FutureTask#awaitDone is private. Tasks that are cancelled before they are started will be no-op.
             */
            if (startedOrCancelled.CompareAndSet(false, true))
            {
                // task is cancelled hence it has no results to return. That's fine: they would be
                // ignored anyway.
                Set(default(T));
                return true;
            }

            return false;
        }
    }
}
