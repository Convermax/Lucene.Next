namespace Lucene.Support;

public abstract class AbstractExecutorService : ExecutorService
{
    public override void Dispose()
    {
        throw new NotImplementedException();
    }

    public abstract bool IsTerminated { get; }

    public abstract bool IsShutdown { get; }
}
