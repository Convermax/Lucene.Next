
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Xunit;

namespace J2N;
public class ThreadWrapper:IComparable<Thread>, IDisposable
{
    private Action? action;
    private Thread thread;
    static ConditionalWeakTable<Thread, ThreadWrapper> threads = new ConditionalWeakTable<Thread, ThreadWrapper>();
    private Action<ThreadWrapper, Exception>? uncaughtExceptionHandler;
    private static Action<ThreadWrapper, Exception>? defaultUncaughtExceptionHandler;
    private bool finished;
    private Task WaitTask;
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
        //WaitTask = Task.Delay(iVal).ContinueWith((arg) => { if (!finished) thread.Interrupt(); });
        //WaitTask.Start();
    }

    public static void SetInterruptTimer(int ms)
    {
        interruptAfter = ms;
    }

    public ThreadWrapper(Runnable r, string name): this(r)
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
        catch (Exception ex) when(!System.Diagnostics.Debugger.IsAttached)
        {
            if ((uncaughtExceptionHandler ?? defaultUncaughtExceptionHandler) is { } handler)
                handler(this, ex);
            else
                Console.Error.WriteLine($"Exception in thread \"{GetName()}\" {ex}");
        }
        finally
        {
            finished = true;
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
    static int i = 0;

    public bool IsInterrupted { get; internal set; }

    public void Join()
    {
        thread.Join();
    }
    /// <summary>As in Java, a time of zero waits for ever.</summary>
    public void Join(long millis)
    {
        thread.Join(millis == 0 ? System.Threading.Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(millis));
    }

    public void SetPriority(ThreadPriority priority)
    {
        thread.Priority = priority;
    }

    public static void OnSpinWait()
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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
            return false;
        if (l is null || r is null)
            return true;

        return l.ManagedThreadId == r.thread.ManagedThreadId;
    }
    public static bool operator !=(Thread l,  ThreadWrapper r)
    {
        throw new NotImplementedException();
    }
    public static implicit operator ThreadWrapper(Thread b) => ThreadWrapper.Create(b);

    public static ThreadWrapper Create(Thread b)
    {
        if (threads.TryGetValue(b, out var val))
            return val;
        return new ThreadWrapper(b);
    }

    public void Dispose()
    {
        //WaitTask.Dispose();
    }

    private ThreadWrapper(Thread th)
    {
        this.thread = th;
        threads.Add(this.thread, this);
    }
}