namespace J2N;
public class CompletableFuture<T1>:Future<T1>
{
    TaskCompletionSource<T1> tcs = new TaskCompletionSource<T1>();
    public CompletableFuture(T1 r)
    {
        tcs.SetResult(r);
    }
    public CompletableFuture()
    {
    }


    public static CompletableFuture<DummyVoid> AllOf<T>(params CompletableFuture<T>[] completableFutures)
    {
        //TODO: this is silly
        var task = Task.WhenAll(completableFutures.Select(f => f.tcs.Task));
        var res =  new CompletableFuture<DummyVoid>();
        var resTask = task.ContinueWith(task =>
        {
            if (task.IsCanceled)
                res.tcs.SetCanceled();
            else if (task.IsFaulted)
                res.tcs.SetException(task.Exception.InnerExceptions);
            else
                res.tcs.SetResult(new DummyVoid());
        });
        //task.Start();
        return res;
    }

    public static CompletableFuture<R> SupplyAsync<R>(Func<R> func, ExecutorService executorService)
    {
        return new CompletableFuture<R>(func());
    }

    public bool Complete(T1 success)
    {
        var res = this.tcs.Task.IsCompleted;
        tcs.SetResult(success);
        return !res;
    }

    public void Get(long timeout, TimeUnit unit)
    {
        var result = this.tcs.Task.WaitAsync(TimeSpan.FromMilliseconds(unit.ToMillis(timeout))).Result;
    }

    public T? GetNow<T>(T? value)
        where T: struct, T1
    {
        if (this.tcs.Task.IsCompletedSuccessfully)
            return (T)this.tcs.Task.Result;
        if (this.tcs.Task.IsCanceled)
            throw new TaskCanceledException();
        if (this.tcs.Task.IsFaulted)
            throw new CompletionException("Faulted", null);
        return value;
    }

    public bool IsDone()
    {
        return this.tcs.Task.IsCompleted;
    }

    public virtual bool Cancel(bool v)
    {
        throw new NotImplementedException();
    }

    public T1 Get()
    {
        return this.tcs.Task.Result;
    }

    public T1 Get(int v, TimeUnit sECONDS)
    {
        throw new NotImplementedException();
    }

    public static CompletableFuture<DummyVoid> CompletedFuture(object value)
    {
        throw new NotImplementedException();
    }
}