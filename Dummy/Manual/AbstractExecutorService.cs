namespace System;
public abstract class AbstractExecutorService:ExecutorService
{

    public abstract bool IsTerminated();

    public abstract bool IsShutdown();

    public abstract bool AwaitTermination(long timeout, TimeUnit unit);
}