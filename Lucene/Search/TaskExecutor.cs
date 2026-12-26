using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Scheduler wrapper responsible for the execution of concurrent tasks. Used to parallelize search
/// across segments as well as query rewrite in some cases. Exposes a single <c>InvokeAll(ICollection)</c> method that takes a collection of <see cref="Func{TResult}"/>s and executes them
/// concurrently. Once all but one task have been submitted to the scheduler, it tries to run as many
/// tasks as possible on the calling thread, then waits for all tasks that have been executed in
/// parallel on the scheduler to be completed and then returns a list with the obtained results.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class TaskExecutor
{
    private readonly TaskScheduler scheduler;

    /// <summary>
    /// Creates a TaskExecutor instance.
    /// </summary>
    /// <param name="scheduler">the scheduler to be used for running tasks concurrently</param>
    public TaskExecutor(TaskScheduler scheduler)
    {
        this.scheduler = Objects.RequireNonNull(scheduler, "TaskScheduler is null");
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
    public IList<T> InvokeAll<T>(ICollection<Func<T>> callables)
    {
        int count = callables.Count;
        if (count == 0)
        {
            return new List<T>(0);
        }

        if (count == 1)
        {
            foreach (Func<T> callable in callables)
            {
                return new List<T>(1) { callable() };
            }
        }

        WorkItem<T>[] items = new WorkItem<T>[count];
        int idx = 0;
        foreach (Func<T> callable in callables)
        {
            items[idx++] = new WorkItem<T>(callable, items);
        }

        // taskId provides the first index of an un-executed task in items
        AtomicInt32 taskId = new AtomicInt32(0);
        // we fork count - 1 tasks to execute at least one task on the current thread to
        // minimize needless forking and blocking of the current thread
        Action work = () =>
        {
            int next = taskId.GetAndIncrement();
            if (next < count)
            {
                items[next].Run();
            }
        };
        for (int j = 0; j < count - 1; j++)
        {
            try
            {
                Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, scheduler);
            }
            catch (TaskSchedulerException)
            {
                // Execute directly on the current thread when the scheduler rejects queuing so
                // rejection only reduces parallelism rather than failing the call.
                work();
            }
        }

        // try to execute as many tasks as possible on the current thread to minimize context
        // switching as well as dead-locking if the current thread is part of a bounded scheduler
        int id;
        while ((id = taskId.GetAndIncrement()) < count)
        {
            items[id].Run();
            if (id >= count - 1)
            {
                break;
            }
        }

        return CollectResults(items);
    }

    private static IList<T> CollectResults<T>(WorkItem<T>[] items)
    {
        Exception exc = null;
        IList<T> results = new List<T>(items.Length);
        foreach (WorkItem<T> item in items)
        {
            try
            {
                results.Add(item.Get());
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                exc = IOUtils.UseOrSuppress(exc, new Lucene.Util.ThreadInterruptedException(e));
            }
            catch (Exception e)
            {
                exc = IOUtils.UseOrSuppress(exc, e);
            }
        }

        if (Asserts.Enabled && !AssertAllCompleted(items))
            throw new InvalidOperationException("Some tasks are still running?");
        if (exc != null)
        {
            throw IOUtils.RethrowAlways(exc);
        }

        return results;
    }

    public override string ToString()
    {
        return "TaskExecutor(scheduler=" + scheduler + ')';
    }

    private static bool AssertAllCompleted<T>(WorkItem<T>[] items)
    {
        foreach (WorkItem<T> item in items)
        {
            if (!item.IsDone)
            {
                return false;
            }
        }

        return true;
    }

    private static void CancelAll<T>(WorkItem<T>[] items)
    {
        foreach (WorkItem<T> item in items)
        {
            item.Cancel();
        }
    }

    private sealed class WorkItem<T>
    {
        private readonly Func<T> callable;
        private readonly WorkItem<T>[] items;
        private readonly AtomicBoolean startedOrCancelled = new AtomicBoolean(false);
        private readonly TaskCompletionSource<T> done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal WorkItem(Func<T> callable, WorkItem<T>[] items)
        {
            this.callable = callable;
            this.items = items;
        }

        internal bool IsDone => done.Task.IsCompleted;

        internal void Run()
        {
            if (!startedOrCancelled.CompareAndSet(false, true))
            {
                return;
            }

            try
            {
                done.TrySetResult(callable());
            }
            catch (Exception t)
            {
                done.TrySetException(t);
                CancelAll(items);
            }
        }

        internal void Cancel()
        {
            if (startedOrCancelled.CompareAndSet(false, true))
            {
                // Tasks cancelled before starting produce no result; their results are ignored.
                done.TrySetResult(default(T));
            }
        }

        internal T Get()
        {
            return done.Task.GetAwaiter().GetResult();
        }
    }
}
