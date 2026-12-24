namespace Lucene.Support;

public class ScheduledThreadPoolExecutor
{
    private readonly CancellationTokenSource shutdown = new CancellationTokenSource();

    public ScheduledThreadPoolExecutor(int corePoolSize)
    {
        if (corePoolSize < 0)
            throw new ArgumentException("corePoolSize < 0");
    }

    public ScheduledThreadPoolExecutor(int corePoolSize, ThreadFactory threadFactory) : this(corePoolSize)
    {
        ArgumentNullException.ThrowIfNull(threadFactory);
    }

    // As in Java, a command that throws ends its own schedule; the returned task carries the exception.
    public System.Threading.Tasks.Task ScheduleWithFixedDelay(Action command, long initialDelay, long delay, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(unit);
        if (delay <= 0)
            throw new ArgumentException("delay <= 0");
        if (shutdown.IsCancellationRequested)
            throw new RejectedExecutionException("Already shutdown");

        return System.Threading.Tasks.Task.Factory.StartNew(() =>
        {
            var wait = unit.ToNanos(initialDelay);
            while (!AwaitShutdown(wait))
            {
                command();
                wait = unit.ToNanos(delay);
            }
        }, CancellationToken.None, System.Threading.Tasks.TaskCreationOptions.LongRunning, System.Threading.Tasks.TaskScheduler.Default);
    }

    private bool AwaitShutdown(long nanos)
    {
        var millis = nanos <= 0 ? 0 : (nanos - 1) / 1_000_000 + 1;
        do
        {
            var step = (int)Math.Min(millis, int.MaxValue);
            if (shutdown.Token.WaitHandle.WaitOne(step))
                return true;
            millis -= step;
        } while (millis > 0);
        return false;
    }

    public void Shutdown()
    {
        shutdown.Cancel();
    }
}
