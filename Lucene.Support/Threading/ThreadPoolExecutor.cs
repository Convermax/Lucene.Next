using System.Diagnostics;

namespace Lucene.Support;

public class ThreadPoolExecutor : ExecutorService
{
    private readonly Action<Runnable>? action;
    private readonly object sync = new object();
    private readonly Queue<Runnable> queue = new Queue<Runnable>();
    private readonly Queue<Runnable> directHandoffs = new Queue<Runnable>();
    private readonly HashSet<ThreadWrapper> workers = new HashSet<ThreadWrapper>();

    private int corePoolSize;
    private int maximumPoolSize;
    private long keepAliveNanos;
    private bool synchronousHandoff;
    private int queueCapacity = int.MaxValue;
    private ThreadFactory? threadFactory;
    private bool shutdown;
    private bool stop;
    private int idleWorkers;

    public ThreadPoolExecutor(Action<Runnable> action)
    {
        this.action = action ?? throw new ArgumentNullException(nameof(action));
    }

    public ThreadPoolExecutor(ThreadFactory threadFactory)
    {
        Init(0, int.MaxValue, 60L, TimeUnit.SECONDS, true, threadFactory);
    }

    public ThreadPoolExecutor(int threadCount, ThreadFactory threadFactory)
    {
        Init(threadCount, threadCount, 0L, TimeUnit.MILLISECONDS, false, threadFactory);
    }

    public ThreadPoolExecutor(int corePoolSize, int maximumPoolSize, long keepAliveTime, object unit, SynchronousQueue synchronousQueue, ThreadFactory threadFactory)
    {
        ArgumentNullException.ThrowIfNull(synchronousQueue);
        if (synchronousQueue.QueueCapacity > 0)
        {
            queueCapacity = synchronousQueue.QueueCapacity;
            Init(corePoolSize, maximumPoolSize, keepAliveTime, (TimeUnit)unit, false, threadFactory);
        }
        else
        {
            Init(corePoolSize, maximumPoolSize, keepAliveTime, (TimeUnit)unit, true, threadFactory);
        }
    }

    public ThreadPoolExecutor(int corePoolSize, int maximumPoolSize, long keepAliveTime, TimeUnit unit, LinkedBlockingQueue<Runnable> workQueue, ThreadFactory threadFactory)
    {
        ArgumentNullException.ThrowIfNull(workQueue);
        Init(corePoolSize, maximumPoolSize, keepAliveTime, unit, false, threadFactory);
    }

    private void Init(int corePoolSize, int maximumPoolSize, long keepAliveTime, TimeUnit unit, bool synchronousHandoff, ThreadFactory? threadFactory)
    {
        if (corePoolSize < 0 || maximumPoolSize <= 0 || maximumPoolSize < corePoolSize || keepAliveTime < 0)
            throw new ArgumentException($"Invalid pool parameters: core={corePoolSize}, max={maximumPoolSize}, keepAlive={keepAliveTime}");
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(threadFactory);
        this.corePoolSize = corePoolSize;
        this.maximumPoolSize = maximumPoolSize;
        this.keepAliveNanos = unit.ToNanos(keepAliveTime);
        this.synchronousHandoff = synchronousHandoff;
        this.threadFactory = threadFactory;
    }

    public override void Execute(Runnable command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (action is not null)
        {
            lock (sync)
            {
                if (shutdown)
                    throw new RejectedExecutionException("Already shutdown");
            }
            action(command);
            return;
        }

        ThreadWrapper? toStart = null;
        lock (sync)
        {
            if (shutdown)
                throw new RejectedExecutionException("Already shutdown");

            if (synchronousHandoff)
            {
                if (idleWorkers > directHandoffs.Count)
                {
                    directHandoffs.Enqueue(command);
                    Monitor.Pulse(sync);
                    return;
                }
                if (workers.Count < maximumPoolSize)
                {
                    toStart = CreateWorkerLocked(command);
                }
                else
                {
                    throw new RejectedExecutionException("Thread pool exhausted");
                }
            }
            else if (workers.Count < corePoolSize)
            {
                toStart = CreateWorkerLocked(command);
            }
            else if (queue.Count < queueCapacity)
            {
                queue.Enqueue(command);
                if (workers.Count == 0 && maximumPoolSize > 0)
                    toStart = CreateWorkerLocked(null);
                else
                    Monitor.Pulse(sync);
            }
            else if (workers.Count < maximumPoolSize)
            {
                toStart = CreateWorkerLocked(command);
            }
            else
            {
                throw new RejectedExecutionException("Thread pool queue is full");
            }
        }

        StartWorker(toStart);
    }

    private ThreadWrapper CreateWorkerLocked(Runnable? firstTask)
    {
        ThreadWrapper? self = null;
        self = threadFactory!.NewThread(() => RunWorker(firstTask, self!));
        workers.Add(self);
        return self;
    }

    private void StartWorker(ThreadWrapper? worker)
    {
        if (worker is null)
            return;
        try
        {
            worker.Start();
        }
        catch
        {
            lock (sync)
            {
                workers.Remove(worker);
                if (shutdown && workers.Count == 0)
                    Monitor.PulseAll(sync);
            }
            throw;
        }
    }

    private void RunWorker(Runnable? firstTask, ThreadWrapper self)
    {
        Runnable? task = firstTask;
        bool completedAbruptly = true;
        try
        {
            while (task is not null || (task = GetTask()) is not null)
            {
                bool shouldInterrupt;
                EnterAsWorker();
                try
                {
                    shouldInterrupt = stop;
                }
                finally
                {
                    Monitor.Exit(sync);
                }
                if (shouldInterrupt && !self.IsInterrupted)
                    self.Interrupt();
                try
                {
                    task();
                }
                finally
                {
                    task = null;
                }
            }
            completedAbruptly = false;
        }
        finally
        {
            ProcessWorkerExit(self, completedAbruptly);
        }
    }

    private Runnable? GetTask()
    {
        long waitStart = 0;
        bool waiting = false;
        EnterAsWorker();
        try
        {
            while (true)
            {
                if (stop)
                    return null;
                if (directHandoffs.Count > 0)
                    return directHandoffs.Dequeue();
                if (queue.Count > 0)
                    return queue.Dequeue();
                if (shutdown)
                    return null;

                bool timed = workers.Count > corePoolSize;
                if (timed && keepAliveNanos <= 0)
                    return null;

                if (timed)
                {
                    if (!waiting)
                    {
                        waitStart = Stopwatch.GetTimestamp();
                        waiting = true;
                    }
                    long remainingNanos = keepAliveNanos - Stopwatch.GetElapsedTime(waitStart).Ticks * 100;
                    if (remainingNanos <= 0)
                        return null;
                    int waitMs = (int)Math.Min((remainingNanos - 1) / 1_000_000 + 1, int.MaxValue);
                    idleWorkers++;
                    try
                    {
                        Monitor.Wait(sync, waitMs);
                    }
                    catch (ThreadInterruptedException)
                    {
                        EnterAsWorker();
                        waiting = false;
                    }
                    finally
                    {
                        idleWorkers--;
                    }
                }
                else
                {
                    waiting = false;
                    idleWorkers++;
                    try
                    {
                        Monitor.Wait(sync);
                    }
                    catch (ThreadInterruptedException)
                    {
                        EnterAsWorker();
                    }
                    finally
                    {
                        idleWorkers--;
                    }
                }
            }
        }
        finally
        {
            Monitor.Exit(sync);
        }
    }

    private void ProcessWorkerExit(ThreadWrapper self, bool completedAbruptly)
    {
        ThreadWrapper? replacement = null;
        EnterAsWorker();
        try
        {
            workers.Remove(self);
            if (!stop && workers.Count < maximumPoolSize)
            {
                bool needReplacement = (completedAbruptly && !shutdown && workers.Count < corePoolSize)
                    || ((queue.Count > 0 || directHandoffs.Count > 0) && workers.Count == 0);
                if (needReplacement)
                    replacement = CreateWorkerLocked(null);
            }
            if (shutdown && workers.Count == 0)
                Monitor.PulseAll(sync);
        }
        finally
        {
            Monitor.Exit(sync);
        }

        StartWorker(replacement);
    }

    // Java's workers take the lock with ReentrantLock.lock(), which an interrupt does not disturb. Out of a lock statement it is
    // thrown, and the worker would end without signing off. An interrupt that arrives here is too late for its task and is dropped.
    // After an interrupted Monitor.Wait the lock should be ours again, but .NET 11 does not always see to that.
    private void EnterAsWorker()
    {
        while (!Monitor.IsEntered(sync))
        {
            try
            {
                Monitor.Enter(sync);
            }
            catch (ThreadInterruptedException)
            {
            }
        }
    }

    public override void Shutdown()
    {
        base.Shutdown();
        lock (sync)
        {
            shutdown = true;
            Monitor.PulseAll(sync);
        }
    }

    public override IList<Runnable> ShutdownNow()
    {
        base.Shutdown();
        List<Runnable> remaining;
        ThreadWrapper[] toInterrupt;
        lock (sync)
        {
            shutdown = true;
            stop = true;
            remaining = new List<Runnable>(directHandoffs.Count + queue.Count);
            while (directHandoffs.Count > 0)
                remaining.Add(directHandoffs.Dequeue());
            while (queue.Count > 0)
                remaining.Add(queue.Dequeue());
            toInterrupt = workers.ToArray();
            Monitor.PulseAll(sync);
        }
        foreach (var worker in toInterrupt)
            worker.Interrupt();
        return remaining;
    }

    public override bool AwaitTermination(long timeout, TimeUnit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (action is not null)
        {
            lock (sync)
            {
                return shutdown;
            }
        }

        long timeoutNanos = unit.ToNanos(timeout);
        long start = Stopwatch.GetTimestamp();
        lock (sync)
        {
            while (!(shutdown && workers.Count == 0))
            {
                long remainingNanos = timeoutNanos - Stopwatch.GetElapsedTime(start).Ticks * 100;
                if (remainingNanos <= 0)
                    return false;
                int waitMs = (int)Math.Min((remainingNanos - 1) / 1_000_000 + 1, int.MaxValue);
                Monitor.Wait(sync, waitMs);
            }
            return true;
        }
    }

    public override void Dispose()
    {
        Shutdown();
    }
}
