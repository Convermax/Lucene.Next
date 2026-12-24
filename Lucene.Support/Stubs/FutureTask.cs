namespace Lucene.Support;

public class FutureTask<T> : RunnableFuture<T>
{
    public FutureTask(Func<T> arg1) : base(arg1)
    {
    }

    public FutureTask(Callable<T> arg1) : base(() => arg1())
    {
        //TODO: replace callable with Func<T>
    }

    public FutureTask(Runnable dummyRunnable, T value) : base(() => { dummyRunnable.Invoke(); return value; })
    {
    }
}
