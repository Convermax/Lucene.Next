namespace Lucene.Support;

public abstract class ExecutorService : Executor, IDisposable
{
    private volatile bool shut;

    public abstract bool AwaitTermination(long v, TimeUnit unit);
    public abstract void Dispose();

    public IEnumerable<CompletableFuture<T>> InvokeAll<T>(IList<Func<T>> tasks)
    {
        throw new NotImplementedException();
    }

    public virtual void Shutdown()
    {
        this.shut = true;
    }

    public abstract IList<Runnable> ShutdownNow();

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
