namespace Lucene.Support;

public class FutureTask<T> : RunnableFuture<T>
{
    public FutureTask(Callable<T> arg1) : base(WrapCallable(arg1))
    {
    }

    public FutureTask(Runnable runnable, T value) : base(WrapRunnable(runnable, value))
    {
    }

    private static Func<T> WrapCallable(Callable<T> arg1)
    {
        ArgumentNullException.ThrowIfNull(arg1);
        return () => arg1();
    }

    private static Func<T> WrapRunnable(Runnable runnable, T value)
    {
        ArgumentNullException.ThrowIfNull(runnable);
        return () => { runnable.Invoke(); return value; };
    }
}
