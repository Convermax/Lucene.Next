
using System.Numerics;

namespace System;
public class ThreadWrapper:IComparable<Thread>
{
    public ThreadWrapper(ThreadGroup group, Runnable r, string v1, int v2)
    {
    }
    public ThreadWrapper()
    {
    }
    public ThreadWrapper(string name)
    {
    }

    public ThreadWrapper(Thread currentThread)
    {
    }
    public ThreadWrapper(Runnable r)
    {
    }
    public ThreadWrapper(Runnable r, string name)
    {
    }
    public void Interrupt()
    {
        throw new NotImplementedException();
    }

    public string GetName()
    {
        throw new NotImplementedException();
    }
    public string SetName(string name)
    {
        throw new NotImplementedException();
    }
    public string SetDaemon(bool set)
    {
        throw new NotImplementedException();
    }
    public bool IsAlive()
    {
        throw new NotImplementedException();
    }
    public void Start()
    {
        throw new NotImplementedException();
    }
    public void Join()
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }
    public static bool operator !=(ThreadWrapper l, Thread r)
    {
        throw new NotImplementedException();
    }
    public static bool operator ==(Thread l, ThreadWrapper r)
    {
        throw new NotImplementedException();
    }
    public static bool operator !=(Thread l,  ThreadWrapper r)
    {
        throw new NotImplementedException();
    }
    public static implicit operator ThreadWrapper(Thread b) => throw new NotImplementedException();
}