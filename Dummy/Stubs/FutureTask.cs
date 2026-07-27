
namespace J2N;
public class FutureTask<T>: RunnableFuture<T>
{

    public FutureTask(Func<T> arg1):base(arg1)
    {
    }
    public FutureTask(Callable<T> arg1) : base(() => arg1())
    {
        //TODO: replace callable with Func<T>
    }
    public FutureTask(Callable<T> arg1, IList<RunnableFuture<T>> futures) : base(() => arg1())
    {
        throw new NotImplementedException();
    }

    public FutureTask(Runnable dummyRunnable, T value) : base(() => { dummyRunnable.Invoke(); return value; })
    {
    }

    public void Set(T value)
    {
        throw new NotImplementedException();
    }

    protected virtual void SetException(Exception t)
    {
        throw new NotImplementedException();
    }
}