namespace System;
public class CompletableFuture<T1>:Future<T1>
{

    public CompletableFuture(T1 r):base(r)
    {
    }
    public CompletableFuture() : base()
    {
    }


    public static CompletableFuture<DummyVoid> AllOf<T>(params CompletableFuture<T>[] completableFutures)
    {
        foreach(var future in completableFutures)
        {
            future.Get();
        }
        return new CompletableFuture<DummyVoid>(new DummyVoid());
    }

    public static CompletableFuture<R> SupplyAsync<R>(Func<R> func, ExecutorService executorService)
    {
        return new CompletableFuture<R>(func());
    }

    public bool Complete(T1 success)
    {
        var res = this.complete;
        this.complete = true;
        this.val = success;
        return !res;
    }

    public void Get(long timeout, TimeUnit unit)
    {
        throw new NotImplementedException();
    }

    public T1 GetNow(object value)
    {
        throw new NotImplementedException();
    }

    public bool IsDone()
    {
        return complete;
    }
}