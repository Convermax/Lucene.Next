namespace System;
public abstract class AbstractExecutorService
{

    public abstract void Execute(Runnable command);

    public abstract IList<Runnable> ShutdownNow();

    public abstract void Shutdown();

    public abstract bool IsTerminated();

    public abstract bool IsShutdown();

    public abstract bool AwaitTermination(long timeout, TimeUnit unit);
}