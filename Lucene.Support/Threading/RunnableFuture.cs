namespace Lucene.Support;

public class RunnableFuture<T1> : IFuture<T1>
{
    private readonly object sync = new object();
    private Func<T1> callback;
    private Thread? runner;
    private bool done;
    private bool cancelled;
    private T1? val;
    private Exception? exception;

    public RunnableFuture(Func<T1> arg1) : base()
    {
        ArgumentNullException.ThrowIfNull(arg1);
        this.callback = arg1;
    }

    public virtual bool Cancel(bool mayInterruptIfRunning)
    {
        lock (sync)
        {
            if (done)
                return false;
            done = true;
            cancelled = true;
            if (mayInterruptIfRunning)
                runner?.Interrupt();
            Monitor.PulseAll(sync);
            return true;
        }
    }

    public T1 Get()
    {
        lock (sync)
        {
            while (!done)
                Monitor.Wait(sync);
            return Report();
        }
    }

    public T1 Get(int v, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var timeout = unit.ToNanos(v);
        lock (sync)
        {
            while (!done)
            {
                var left = timeout - System.Diagnostics.Stopwatch.GetElapsedTime(start).Ticks * 100;
                if (left <= 0)
                    throw new TimeoutException();
                Monitor.Wait(sync, (int)Math.Min((left - 1) / 1_000_000 + 1, int.MaxValue));
            }
            return Report();
        }
    }

    private T1 Report()
    {
        if (cancelled)
            throw new OperationCanceledException();
        if (exception is not null)
            throw new ExecutionException(exception);
        return val!;
    }

    public bool IsDone
    {
        get
        {
            lock (sync)
            {
                return done;
            }
        }
    }

    public virtual void Run()
    {
        lock (sync)
        {
            if (done || runner is not null)
                return;
            runner = Thread.CurrentThread;
        }
        try
        {
            T1 result;
            try
            {
                result = this.callback();
            }
            catch (Exception e)
            {
                SetException(e);
                return;
            }
            Set(result);
        }
        finally
        {
            lock (sync)
            {
                runner = null;
            }
        }
    }

    public void Set(T1 value)
    {
        lock (sync)
        {
            if (done)
                return;
            val = value;
            done = true;
            Monitor.PulseAll(sync);
        }
    }

    protected virtual void SetException(Exception t)
    {
        lock (sync)
        {
            if (done)
                return;
            exception = t;
            done = true;
            Monitor.PulseAll(sync);
        }
    }

    public override string ToString()
    {
        string typeName = GetType().FullName ?? GetType().Name;
        int tick = typeName.IndexOf('`');
        if (tick >= 0)
            typeName = typeName[..tick];
        string state;
        lock (sync)
        {
            state = cancelled
                ? "[Cancelled]"
                : exception is not null
                    ? "[Completed exceptionally]"
                    : done
                        ? "[Completed normally]"
                        : "[Not completed]";
        }
        return typeName + state;
    }
}
