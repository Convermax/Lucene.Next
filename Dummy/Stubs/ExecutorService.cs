
namespace System;
public class ExecutorService : Executor
{
    public virtual bool AwaitTermination(int v, TimeUnit sECONDS)
    {
        throw new NotImplementedException();
    }

    public virtual void Shutdown()
    {
        throw new NotImplementedException();
    }

    public virtual IList<Runnable> ShutdownNow()
    {
        throw new NotImplementedException();
    }

    public Future<T> Submit<T>(Func<T> call)
    {
        throw new NotImplementedException();
    }
}