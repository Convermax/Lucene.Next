
namespace System;
public class ThreadPoolExecutor:ExecutorService
{
    private int v1;
    private int v2;
    private long v3;
    private object mINUTES;
    private SynchronousQueue synchronousQueue;

    public ThreadPoolExecutor(int v1, int v2, long v3, object mINUTES, SynchronousQueue synchronousQueue)
    {
        this.v1 = v1;
        this.v2 = v2;
        this.v3 = v3;
        this.mINUTES = mINUTES;
        this.synchronousQueue = synchronousQueue;
    }

    public ThreadPoolExecutor(int threads1, int threads2, long v, TimeUnit mILLISECONDS, LinkedBlockingQueue<Runnable> linkedBlockingQueue, ThreadFactory namedThreadFactory)
    {
    }

    public void Execute(Action value)
    {
        throw new NotImplementedException();
    }

}