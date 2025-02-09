
namespace System;
public class Future<T1>
{
    internal T1 val;

    public Future(T1 val)
    {
        this.val = val;
    }
    public Future()
    {
    }

    public virtual bool Cancel(bool v)
    {
        throw new NotImplementedException();
    }
    public T1 Get()
    {
        return val;
    }

    public T1 Get(int v, TimeUnit sECONDS)
    {
        return val;
    }
}