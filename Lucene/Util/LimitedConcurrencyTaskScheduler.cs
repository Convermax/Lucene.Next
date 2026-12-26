namespace Lucene.Util;

/// <summary>
/// A <see cref="TaskScheduler"/> that limits concurrent execution to a fixed maximum degree of
/// parallelism using the .NET thread pool.
/// </summary>
internal sealed class LimitedConcurrencyTaskScheduler : TaskScheduler
{
    [ThreadStatic]
    private static LimitedConcurrencyTaskScheduler? currentScheduler;

    private readonly LinkedList<Task> tasks = new();
    private readonly int maxDegreeOfParallelism;
    private int delegatesQueuedOrRunning;

    internal LimitedConcurrencyTaskScheduler(int maxDegreeOfParallelism)
    {
        if (maxDegreeOfParallelism < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDegreeOfParallelism), "must be >= 1");
        }

        this.maxDegreeOfParallelism = maxDegreeOfParallelism;
    }

    public override int MaximumConcurrencyLevel => maxDegreeOfParallelism;

    protected override void QueueTask(Task task)
    {
        bool startWorker;
        lock (tasks)
        {
            tasks.AddLast(task);
            startWorker = delegatesQueuedOrRunning < maxDegreeOfParallelism;
            if (startWorker)
            {
                delegatesQueuedOrRunning++;
            }
        }

        if (startWorker)
        {
            Task.Factory.StartNew(ProcessTasks, CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }
    }

    private void ProcessTasks()
    {
        LimitedConcurrencyTaskScheduler? prev = currentScheduler;
        currentScheduler = this;
        bool decremented = false;
        try
        {
            while (true)
            {
                Task item;
                lock (tasks)
                {
                    if (tasks.Count == 0)
                    {
                        delegatesQueuedOrRunning--;
                        decremented = true;
                        break;
                    }

                    item = tasks.First!.Value;
                    tasks.RemoveFirst();
                }

                TryExecuteTask(item);
            }
        }
        finally
        {
            currentScheduler = prev;
            if (!decremented)
            {
                lock (tasks)
                {
                    delegatesQueuedOrRunning--;
                }
            }
        }
    }

    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
    {
        if (currentScheduler != this)
        {
            return false;
        }

        if (taskWasPreviouslyQueued && !TryDequeue(task))
        {
            return false;
        }

        return TryExecuteTask(task);
    }

    protected override bool TryDequeue(Task task)
    {
        lock (tasks)
        {
            return tasks.Remove(task);
        }
    }

    protected override IEnumerable<Task> GetScheduledTasks()
    {
        lock (tasks)
        {
            return tasks.ToArray();
        }
    }
}
