namespace Lucene.Support;

public class FutureTask<T> : RunnableFuture<T>
{
    public FutureTask(Callable<T> arg1) : base(WrapCallable(arg1))
    {
    }

    public FutureTask(Runnable dummyRunnable, T value) : base(WrapRunnable(dummyRunnable, value))
    {
    }

    private static Func<T> WrapCallable(Callable<T> arg1)
    {
        ArgumentNullException.ThrowIfNull(arg1);
        return () => arg1();
    }

    private static Func<T> WrapRunnable(Runnable dummyRunnable, T value)
    {
        ArgumentNullException.ThrowIfNull(dummyRunnable);
        return () => { dummyRunnable.Invoke(); return value; };
    }
}
