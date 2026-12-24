using System.Runtime.CompilerServices;

namespace Lucene.Support;

public class ThreadWrapper : IComparable<Thread>, IDisposable
{
    private Action? action;
    private Thread thread;
    static ConditionalWeakTable<Thread, ThreadWrapper> threads = new ConditionalWeakTable<Thread, ThreadWrapper>();
    private Action<ThreadWrapper, Exception>? uncaughtExceptionHandler;
    private static Action<ThreadWrapper, Exception>? defaultUncaughtExceptionHandler;
    private static int? interruptAfter = null;

    public ThreadWrapper(ThreadGroup group, Runnable r, string name, int stackSize)
    {
        this.action = () => r();
        this.thread = new Thread(RunWrapper, stackSize);
        this.thread.Name = name;
        threads.Add(this.thread, this);
        Abort();
    }

    public ThreadWrapper()
    {
        if (this.GetType().GetMethod("Run") == typeof(ThreadWrapper).GetMethod("Run"))
            throw new NotImplementedException();
        this.thread = new Thread(RunWrapper);
        threads.Add(this.thread, this);
        Abort();
    }

    public ThreadWrapper(string name)
    {
        this.thread = new Thread(RunWrapper);
        this.thread.Name = name;
        threads.Add(this.thread, this);
        Abort();
    }

    public ThreadWrapper(Runnable r)
    {
        this.action = () => r();
        this.thread = new Thread(RunWrapper);
        threads.Add(this.thread, this);
        Abort();
    }

    private void Abort()
    {
        //if (interruptAfter is not int iVal)
        //    return;
    }

    public static void SetInterruptTimer(int ms)
    {
        interruptAfter = ms;
    }

    public ThreadWrapper(Runnable r, string name) : this(r)
    {
        this.thread.Name = name;
    }

    public virtual void Run()
    {
        if (this.action is not null)
            this.action();
        else
            throw new NotImplementedException();
    }

    public void RunWrapper()
    {
        try
        {
            Run();
        }
        catch (Exception ex) when (!System.Diagnostics.Debugger.IsAttached)
        {
            if ((uncaughtExceptionHandler ?? defaultUncaughtExceptionHandler) is { } handler)
                handler(this, ex);
            else
                Console.Error.WriteLine($"Exception in thread \"{GetName()}\" {ex}");
        }
    }

    public void Interrupt()
    {
        this.IsInterrupted = true;
        this.thread.Interrupt();
    }

    public void SetUncaughtExceptionHandler(Action<ThreadWrapper, Exception> handler)
    {
        uncaughtExceptionHandler = handler;
    }

    public static void SetDefaultUncaughtExceptionHandler(Action<ThreadWrapper, Exception>? handler)
    {
        defaultUncaughtExceptionHandler = handler;
    }

    public string GetName()
    {
        return ThreadingUtils.GetName(thread);
    }

    public void SetName(string name)
    {
        this.thread.Name = name;
    }

    public void SetDaemon(bool set)
    {
        thread.IsBackground = set;
    }

    public bool IsAlive()
    {
        return thread.IsAlive;
    }

    public void Start()
    {
        thread.Start();
    }

    public bool IsInterrupted { get; internal set; }

    public void Join()
    {
        thread.Join();
    }

    /// <summary>As in Java, a time of zero waits for ever.</summary>
    public void Join(long millis)
    {
        if (millis < 0)
            throw new ArgumentException("timeout value is negative");
        thread.Join(millis == 0 ? System.Threading.Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(millis));
    }

    public void SetPriority(ThreadPriority priority)
    {
        thread.Priority = priority;
    }

    public int CompareTo(Thread? other)
    {
        throw new NotImplementedException();
    }

    public StackTraceElement[] GetStackTrace()
    {
        throw new NotImplementedException();
    }

    public ThreadState GetState()
    {
        return thread.ThreadState;
    }

    public void Sleep(int v)
    {
        if (v < 0)
            throw new ArgumentException("timeout value is negative");
        Thread.Sleep(v);
    }

    public static bool operator ==(ThreadWrapper l, Thread r)
    {
        if (l is null && r is null)
            return true;
        if (l is null || r is null)
            return false;
        return l.thread.ManagedThreadId == r.ManagedThreadId;
    }

    public static bool operator !=(ThreadWrapper l, Thread r)
    {
        if (l is null && r is null)
            return false;
        if (l is null || r is null)
            return true;

        return l.thread.ManagedThreadId != r.ManagedThreadId;
    }

    public static bool operator ==(Thread l, ThreadWrapper r)
    {
        if (l is null && r is null)
            return true;
        if (l is null || r is null)
            return false;

        return l.ManagedThreadId == r.thread.ManagedThreadId;
    }

    public static bool operator !=(Thread l, ThreadWrapper r)
    {
        return !(l == r);
    }

    public override bool Equals(object? obj) => obj is ThreadWrapper other ? thread == other.thread : ReferenceEquals(thread, obj);

    public override int GetHashCode() => thread.GetHashCode();

    public static implicit operator ThreadWrapper(Thread b) => ThreadWrapper.Create(b);

    public static ThreadWrapper Create(Thread b)
    {
        return threads.GetValue(b, static th => new ThreadWrapper(th));
    }

    public void Dispose()
    {
    }

    public override string ToString() => JavaText.Format(thread);

    private ThreadWrapper(Thread th)
    {
        this.thread = th;
    }
}
