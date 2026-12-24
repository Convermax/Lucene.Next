namespace Lucene.Support;

public class CompletableFuture<T1> : Future<T1>
{
    TaskCompletionSource<T1> tcs = new TaskCompletionSource<T1>();
    public CompletableFuture(T1 r)
    {
        tcs.SetResult(r);
    }

    public CompletableFuture()
    {
    }

    public static CompletableFuture<JavaVoid> AllOf<T>(params CompletableFuture<T>[] completableFutures)
    {
        //TODO: this is silly
        var task = Task.WhenAll(completableFutures.Select(f => f.tcs.Task));
        var res = new CompletableFuture<JavaVoid>();
        var resTask = task.ContinueWith(task =>
        {
            if (task.IsCanceled)
                res.tcs.SetCanceled();
            else if (task.IsFaulted)
                res.tcs.SetException(task.Exception.InnerExceptions);
            else
                res.tcs.SetResult(new JavaVoid());
        });
        //task.Start();
        return res;
    }

    public static CompletableFuture<R> SupplyAsync<R>(Func<R> func, ExecutorService executorService)
    {
        var future = new CompletableFuture<R>();
        try
        {
            future.Complete(func());
        }
        catch (Exception ex)
        {
            Exception cause = ex is CompletionException ce && ce.InnerException is not null
                ? ce.InnerException
                : ex;
            future.CompleteExceptionally(cause);
        }
        return future;
    }

    public bool Complete(T1 success)
    {
        var res = this.tcs.Task.IsCompleted;
        tcs.SetResult(success);
        return !res;
    }

    public bool CompleteExceptionally(Exception ex)
    {
        return tcs.TrySetException(ex);
    }

    public bool IsCompletedExceptionally()
    {
        return tcs.Task.IsFaulted;
    }

    public void Get(long timeout, TimeUnit unit)
    {
        Await(TimeSpan.FromMilliseconds(Math.Clamp(unit.ToMillis(timeout), 0, int.MaxValue)));
    }

    private T1 Await(TimeSpan timeout)
    {
        var task = this.tcs.Task;
        if (Task.WaitAny(new Task[] { task }, timeout) < 0)
            throw new TimeoutException();
        if (task.IsCanceled)
            throw new OperationCanceledException();
        if (task.IsFaulted)
            throw new ExecutionException(task.Exception!.InnerExceptions[0]);
        return task.Result;
    }

    public T? GetNow<T>(T? value)
        where T : struct, T1
    {
        if (this.tcs.Task.IsCompletedSuccessfully)
            return (T)this.tcs.Task.Result;
        if (this.tcs.Task.IsCanceled)
            throw new TaskCanceledException();
        if (this.tcs.Task.IsFaulted)
            throw new CompletionException("Faulted", this.tcs.Task.Exception!.InnerExceptions[0]);
        return value;
    }

    public bool IsDone()
    {
        return this.tcs.Task.IsCompleted;
    }

    public virtual bool Cancel(bool v)
    {
        this.tcs.TrySetCanceled();
        return this.tcs.Task.IsCanceled;
    }

    public T1 Get()
    {
        return Await(Timeout.InfiniteTimeSpan);
    }

    public T1 Get(int v, TimeUnit sECONDS)
    {
        return Await(TimeSpan.FromMilliseconds(Math.Clamp(sECONDS.ToMillis(v), 0, int.MaxValue)));
    }

    public static CompletableFuture<JavaVoid> CompletedFuture(object value)
    {
        return new CompletableFuture<JavaVoid>(value as JavaVoid);
    }
}
