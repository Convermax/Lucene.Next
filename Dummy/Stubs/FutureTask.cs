
namespace System;
public class FutureTask<T>: RunnableFuture<T>
{
    private Func<T> arg1;
    private Runnable dummyRunnable;
    private object value;

    public FutureTask(Func<T> arg1)
    {
        this.arg1 = arg1;
    }
    public FutureTask(Callable<T> arg1)
    {
        //TODO: replace callable with Func<T>
        this.arg1 = ()=>arg1();
    }

    public FutureTask(Runnable dummyRunnable, object value)
    {
        this.dummyRunnable = dummyRunnable;
        this.value = value;
    }

    public void Set(T value)
    {
        throw new NotImplementedException();
    }

    public void SetException(Exception t)
    {
        throw new NotImplementedException();
    }
}