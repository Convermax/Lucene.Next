namespace Lucene.Support;

public class CyclicBarrier
{
    private int numThreads;
    private Barrier barrier;

    public CyclicBarrier(int numThreads)
    {
        this.numThreads = numThreads;
        this.barrier = new Barrier(numThreads);
    }

    public CyclicBarrier(int numThreads, Runnable checker)
    {
        this.numThreads = numThreads;
        this.barrier = new Barrier(numThreads, (b) => checker());
    }

    public void Await()
    {
        this.barrier.SignalAndWait();
    }

    public void Await(int v, TimeUnit sECONDS)
    {
        this.barrier.SignalAndWait(TimeSpan.FromMilliseconds(sECONDS.ToMillis(v)));
    }
}
