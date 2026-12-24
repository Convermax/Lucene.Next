namespace J2N;

public abstract class AbstractExecutorService : ExecutorService
{
    public override void Dispose()
    {
        throw new NotImplementedException();
    }

    public abstract bool IsTerminated();

    public abstract bool IsShutdown();
}
