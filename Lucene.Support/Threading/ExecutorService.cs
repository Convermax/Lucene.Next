namespace Lucene.Support;

public abstract class ExecutorService : Executor, IDisposable
{
    private volatile bool shut;

    public abstract bool AwaitTermination(long v, TimeUnit unit);
    public abstract void Dispose();

    /// <summary>
    /// Runs the tasks and returns when each has ended, one way or the other.
    /// </summary>
    public IList<IFuture<T>> InvokeAll<T>(IList<Func<T>> tasks)
    {
        List<IFuture<T>> futures = [.. tasks.Select(task => Submit(task))];
        foreach (IFuture<T> future in futures)
        {
            try
            {
                future.Get();
            }
            catch (Exception e) when (e is ExecutionException or OperationCanceledException)
            {
                // whoever asks this future hears of it
            }
        }

        return futures;
    }

    public virtual void Shutdown()
    {
        this.shut = true;
    }

    public abstract IList<Action> ShutdownNow();

    public virtual IFuture<T> Submit<T>(Func<T> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (shut)
            throw new RejectedExecutionException("Already shutdown");

        var future = new RunnableFuture<T>(call);
        Execute(future.Run);
        return future;
    }

    public IFuture<JavaVoid> Submit(Action call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return Submit(() =>
        {
            call();
            return new JavaVoid();
        });
    }
}
