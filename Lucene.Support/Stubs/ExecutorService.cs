namespace Lucene.Support;

public abstract class ExecutorService : Executor, IDisposable
{
    private bool shut;

    public abstract bool AwaitTermination(long v, TimeUnit sECONDS);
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

    public virtual Future<T> Submit<T>(Func<T> call)
    {
        if (shut)
            throw new RejectedExecutionException("Already shutdown");

        var future = new RunnableFuture<T>(call);
        Execute(future.Run);
        return future;
    }

    public Future<JavaVoid> Submit(Action call)
    {
        return Submit(() =>
        {
            call();
            return new JavaVoid();
        });
    }
}
