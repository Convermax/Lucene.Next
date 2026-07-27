

namespace J2N;
public class ThreadPoolExecutor:ExecutorService
{
    private int v1;
    private int v2;
    private long v3;
    private object mINUTES;
    private SynchronousQueue synchronousQueue;
    private Action<Runnable> action;
    private int threadCount;
    private ThreadFactory threadFactory;

    public ThreadPoolExecutor(Action<Runnable> action)
    {
        this.action = action;
    }

    public ThreadPoolExecutor(ThreadFactory threadFactory)
    {
        this.threadFactory = threadFactory;
    }

    public ThreadPoolExecutor(int threadCount, ThreadFactory threadFactory)
    {
        this.threadCount = threadCount;
        this.threadFactory = threadFactory;
    }

    public ThreadPoolExecutor(int v1, int v2, long v3, object mINUTES, SynchronousQueue synchronousQueue)
    {
        this.v1 = v1;
        this.v2 = v2;
        this.v3 = v3;
        this.mINUTES = mINUTES;
        this.synchronousQueue = synchronousQueue;
    }

    public ThreadPoolExecutor(int v1, int v2, long v3, object mINUTES, SynchronousQueue synchronousQueue, ThreadFactory namedThreadFactory)
    {

    }

    public ThreadPoolExecutor(int threads1, int threads2, long v, TimeUnit mILLISECONDS, LinkedBlockingQueue<Runnable> linkedBlockingQueue, ThreadFactory namedThreadFactory)
    {
    }

    public override bool AwaitTermination(long v, TimeUnit sECONDS)
    {
        //throw new NotImplementedException();
        return true;
    }

    public override void Dispose()
    {
    }

    public override void Execute(Runnable value)
    {
        value();
    }


    public override IList<Runnable> ShutdownNow()
    {
        this.Shutdown();
        return new List<Runnable>();
    }
}