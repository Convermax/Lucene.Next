
namespace System;
public class RunnableFuture<T1>: Future<T1>
{
    private Func<T1> callback;
    private bool isRun;
    private T1? val;

    public RunnableFuture(Func<T1> arg1): base() 
    {
        this.callback = arg1;
    }

    public virtual bool Cancel(bool v)
    {
        throw new NotImplementedException();
    }

    public T1 Get()
    {
        if (!isRun)
        {
            throw new NotImplementedException();
        }
        return val;
    }

    public T1 Get(int v, TimeUnit sECONDS)
    {
        if (!isRun)
        {
            throw new NotImplementedException();
        }
        return val;
    }

    public bool IsDone()
    {
        return isRun;
    }

    public virtual void Run()
    {
        if(!isRun)
        {
            val = this.callback();
        }
        isRun = true;
    }
}