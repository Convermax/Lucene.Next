namespace Lucene.Util;

/// <summary>
/// A <see cref="TaskScheduler"/> that executes queued tasks inline on the calling thread.
/// </summary>
internal sealed class SameThreadTaskScheduler : TaskScheduler
{
    internal static readonly SameThreadTaskScheduler Instance = new();

    public override int MaximumConcurrencyLevel => 1;

    protected override void QueueTask(Task task)
    {
        TryExecuteTask(task);
    }

    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
    {
        return !taskWasPreviouslyQueued && TryExecuteTask(task);
    }

    protected override IEnumerable<Task> GetScheduledTasks() => [];
}
