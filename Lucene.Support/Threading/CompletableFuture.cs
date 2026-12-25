namespace Lucene.Support;

public class CompletableFuture<T1> : IFuture<T1>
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
        ArgumentNullException.ThrowIfNull(completableFutures);
        if (completableFutures.Length == 0)
            return new CompletableFuture<JavaVoid>(new JavaVoid());
        var tasks = new Task[completableFutures.Length];
        for (int i = 0; i < completableFutures.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(completableFutures[i]);
            tasks[i] = completableFutures[i].tcs.Task;
        }
        var task = Task.WhenAll(tasks);
        var res = new CompletableFuture<JavaVoid>();
        task.ContinueWith(static (t, state) =>
        {
            var target = (CompletableFuture<JavaVoid>)state!;
            if (t.IsCanceled)
                target.tcs.TrySetException(new OperationCanceledException());
            else if (t.IsFaulted)
                target.tcs.TrySetException(t.Exception!.InnerExceptions[0]);
            else
                target.tcs.TrySetResult(new JavaVoid());
        }, res, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return res;
    }

    public static CompletableFuture<R> SupplyAsync<R>(Func<R> func, ExecutorService executorService)
    {
        ArgumentNullException.ThrowIfNull(func);
        ArgumentNullException.ThrowIfNull(executorService);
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
        return tcs.TrySetResult(success);
    }

    public bool CompleteExceptionally(Exception ex)
    {
        return tcs.TrySetException(ex);
    }

    public bool IsCompletedExceptionally => tcs.Task.IsFaulted || tcs.Task.IsCanceled;

    public void Get(long timeout, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        Await(TimeSpan.FromMilliseconds(Math.Clamp(unit.ToMillis(timeout), 0, int.MaxValue)));
    }

    public void Get(TimeSpan timeout)
    {
        Await(timeout < TimeSpan.Zero ? TimeSpan.Zero : timeout);
    }

    public Task AsTask() => tcs.Task;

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

    public bool IsDone => this.tcs.Task.IsCompleted;

    public virtual bool Cancel(bool v)
    {
        this.tcs.TrySetCanceled();
        return this.tcs.Task.IsCanceled;
    }

    public T1 Get()
    {
        return Await(Timeout.InfiniteTimeSpan);
    }

    public T1 Get(int v, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return Await(TimeSpan.FromMilliseconds(Math.Clamp(unit.ToMillis(v), 0, int.MaxValue)));
    }

    public static CompletableFuture<JavaVoid> CompletedFuture(object value)
    {
        return new CompletableFuture<JavaVoid>(value as JavaVoid);
    }

    public override string ToString()
    {
        var task = tcs.Task;
        string typeName = GetType().FullName ?? GetType().Name;
        int tick = typeName.IndexOf('`');
        if (tick >= 0)
            typeName = typeName[..tick];
        string state = task.IsCanceled
            ? "[Completed exceptionally: CancellationException]"
            : task.IsFaulted
                ? $"[Completed exceptionally: {task.Exception!.InnerExceptions[0].GetType().Name}]"
                : task.IsCompletedSuccessfully
                    ? "[Completed normally]"
                    : "[Not completed]";
        return typeName + state;
    }
}
