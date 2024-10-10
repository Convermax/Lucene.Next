namespace System;
public class CompletableFuture<T1>:Future<T1>
{
    public static CompletableFuture<DummyVoid> AllOf<T>(params CompletableFuture<T>[][] completableFutures)
    {
        throw new NotImplementedException();
    }

    public static CompletableFuture<R> SupplyAsync<R>(Func<R> func, ExecutorService executorService)
    {
        throw new NotImplementedException();
    }

    public bool Complete(T1 success)
    {
        throw new NotImplementedException();
    }

    public T1 Get()
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }
}