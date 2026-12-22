using System;

namespace J2N;

public class ForkJoinPool : ExecutorService
{
    private static readonly ForkJoinPool commonPool = new ForkJoinPool(0, _ => new ForkJoinWorkerThread(null!), null, false);

    public static ForkJoinPool CommonPool() => commonPool;

    public ForkJoinPool(int concurrency, Func<object, ForkJoinWorkerThread> value1, object? value2, bool v)
    {
    }

    public override void Execute(Runnable work)
    {
        work();
    }

    public override bool AwaitTermination(long v, TimeUnit sECONDS) => true;

    public override void Dispose()
    {
    }

    public override void Shutdown()
    {
        base.Shutdown();
    }

    public override IList<Runnable> ShutdownNow() => Array.Empty<Runnable>();
}

public class ForkJoinWorkerThread
{
    public ForkJoinWorkerThread(object? p)
    {
    }
}
