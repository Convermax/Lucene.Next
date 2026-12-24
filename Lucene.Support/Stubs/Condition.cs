using System.Diagnostics;

namespace Lucene.Support;

//TODO: figure out if this right implementation
public class Condition : IDisposable
{
    private Lock @lock;
    private SemaphoreSlim sem;

    public Condition(Lock @lock)
    {
        this.@lock = @lock;
        this.sem = new SemaphoreSlim(0, int.MaxValue);
    }

    public long AwaitNanos(long pauseNanos)
    {
        var sw = new Stopwatch();
        sw.Start();
        if (!sem.Wait(TimeSpan.FromMicroseconds(pauseNanos / 1000d)))
        {
            sw.Stop();
            return 0;
        }
        sw.Stop();
        return (long)Math.Ceiling(sw.Elapsed.TotalNanoseconds);
    }

    public void Dispose()
    {
        sem.Dispose();
    }

    public void Signal()
    {
        sem.Release();
    }

    public void SignalAll()
    {
        while (sem.CurrentCount > 0)
        {
            sem.Release(sem.CurrentCount);
        }
    }
}
