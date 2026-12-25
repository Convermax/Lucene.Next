namespace Lucene.Support;

public class FutureTask<T> : RunnableFuture<T>
{
    public FutureTask(Func<T> arg1) : base(WrapCallable(arg1))
    {
    }

    public FutureTask(Action runnable, T value) : base(WrapRunnable(runnable, value))
    {
    }

    private static Func<T> WrapCallable(Func<T> arg1)
    {
        ArgumentNullException.ThrowIfNull(arg1);
        return () => arg1();
    }

    private static Func<T> WrapRunnable(Action runnable, T value)
    {
        ArgumentNullException.ThrowIfNull(runnable);
        return () => { runnable.Invoke(); return value; };
    }
}
