namespace Lucene.Support;

public class FutureTask<T> : RunnableFuture<T>
{
    public FutureTask(Callable<T> arg1) : base(() => arg1())
    {
    }

    public FutureTask(Runnable dummyRunnable, T value) : base(() => { dummyRunnable.Invoke(); return value; })
    {
    }
}
