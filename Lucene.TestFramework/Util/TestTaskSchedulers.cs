using Lucene.Util;

namespace Lucene.Tests.Util;

/// <summary>
/// Test <see cref="TaskScheduler"/> helpers replacing Java test executors.
/// </summary>
public static class TestTaskSchedulers
{
    public static TaskScheduler SameThread => SameThreadTaskScheduler.Instance;

    public static TaskScheduler CreateLimited(int maxConcurrency) => new LimitedConcurrencyTaskScheduler(maxConcurrency);

    public static TaskScheduler Inline(Action<Action> onQueue) => new InlineTaskScheduler(onQueue);

    public static TaskScheduler CreateBoundedRejecting(int maxConcurrency, int maxQueueLength) =>
        new BoundedRejectingTaskScheduler(maxConcurrency, maxQueueLength);

    public static TaskScheduler Wrap(TaskScheduler inner, Action onQueue) => new CountingTaskScheduler(inner, onQueue);

    private sealed class InlineTaskScheduler(Action<Action> onQueue) : TaskScheduler
    {
        public override int MaximumConcurrencyLevel => 1;

        protected override void QueueTask(Task task)
        {
            onQueue(() => TryExecuteTask(task));
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            return !taskWasPreviouslyQueued && TryExecuteTask(task);
        }

        protected override IEnumerable<Task> GetScheduledTasks() => [];
    }

    private sealed class CountingTaskScheduler(TaskScheduler inner, Action onQueue) : TaskScheduler
    {
        public override int MaximumConcurrencyLevel => inner.MaximumConcurrencyLevel;

        protected override void QueueTask(Task task)
        {
            onQueue();
            Task.Factory.StartNew(() => TryExecuteTask(task), CancellationToken.None, TaskCreationOptions.DenyChildAttach, inner);
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            return !taskWasPreviouslyQueued && TryExecuteTask(task);
        }

        protected override IEnumerable<Task> GetScheduledTasks() => [];
    }

    private sealed class BoundedRejectingTaskScheduler : TaskScheduler
    {
        private readonly Queue<Task> queue = new();
        private readonly int maxConcurrency;
        private readonly int maxQueueLength;
        private int active;

        internal BoundedRejectingTaskScheduler(int maxConcurrency, int maxQueueLength)
        {
            this.maxConcurrency = maxConcurrency;
            this.maxQueueLength = maxQueueLength;
        }

        public override int MaximumConcurrencyLevel => maxConcurrency;

        protected override void QueueTask(Task task)
        {
            bool startWorker;
            lock (queue)
            {
                if (active < maxConcurrency)
                {
                    active++;
                    queue.Enqueue(task);
                    startWorker = true;
                }
                else if (queue.Count < maxQueueLength)
                {
                    queue.Enqueue(task);
                    startWorker = false;
                }
                else
                {
                    throw new TaskSchedulerException("Queue is full");
                }
            }

            if (startWorker)
            {
                Task.Factory.StartNew(ProcessTasks, CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
            }
        }

        private void ProcessTasks()
        {
            while (true)
            {
                Task item;
                lock (queue)
                {
                    if (queue.Count == 0)
                    {
                        active--;
                        return;
                    }

                    item = queue.Dequeue();
                }

                TryExecuteTask(item);
            }
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            lock (queue)
            {
                return queue.ToArray();
            }
        }
    }
}
