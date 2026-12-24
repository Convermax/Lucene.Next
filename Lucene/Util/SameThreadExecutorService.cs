using J2N;

namespace Lucene.Util;

public sealed class SameThreadExecutorService : AbstractExecutorService
{
    private volatile bool shutdown;
    public override void Execute(Runnable command)
    {
        CheckShutdown();
        command();
    }

    public override IList<Runnable> ShutdownNow()
    {
        Shutdown();
        return Collections.EmptyList<Runnable>();
    }

    public override void Shutdown()
    {
        this.shutdown = true;
    }

    public override bool IsTerminated()
    {
        // Simplified: we don't check for any threads hanging in execute (we could
        // introduce an atomic counter, but there seems to be no point).
        return shutdown == true;
    }

    public override bool IsShutdown()
    {
        return shutdown == true;
    }

    public override bool AwaitTermination(long timeout, TimeUnit unit)
    {
        // See comment in isTerminated();
        return true;
    }

    private void CheckShutdown()
    {
        if (shutdown)
        {
            throw new RejectedExecutionException("Executor is shut down.");
        }
    }
}
