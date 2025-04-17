
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace System;
public class ThreadWrapper:IComparable<Thread>
{
    private Action? action;
    private Thread thread;
    static ConditionalWeakTable<Thread, ThreadWrapper> threads = new ConditionalWeakTable<Thread, ThreadWrapper>();

    public ThreadWrapper(ThreadGroup group, Runnable r, string name, int stackSize)
    {
        this.action = () => r();
        this.thread = new Thread(Run, stackSize);
        this.thread.Name = name;
        threads.Add(this.thread, this);
    }
    public ThreadWrapper()
    {
        this.thread = new Thread(Run);
        threads.Add(this.thread, this);
    }
    public ThreadWrapper(string name)
    {
        this.thread = new Thread(Run);
        this.thread.Name = name;
        threads.Add(this.thread, this);
    }

    public ThreadWrapper(Runnable r)
    {
        this.action = () => r();
        this.thread = new Thread(Run);
        threads.Add(this.thread, this);
    }
    public ThreadWrapper(Runnable r, string name): this(r)
    {
        this.thread.Name = name;
    }
    public virtual void Run()
    {
        if(this.action is not null)
        this.action();
    }
    public void Interrupt()
    {
        throw new NotImplementedException();
    }

    public string GetName()
    {
        return thread.Name;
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
    public void Join()
    {
        thread.Join();
    }
    public void Join(int v)
    {
        throw new NotImplementedException();
    }

    public void SetPriority(object nORM_PRIORITY)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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
        throw new NotImplementedException();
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

    private ThreadWrapper(Thread th)
    {
        this.thread = th;
        threads.Add(this.thread, this);
    }
}