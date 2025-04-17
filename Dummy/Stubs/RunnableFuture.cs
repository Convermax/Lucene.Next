
namespace System;
public class RunnableFuture<T1>: Future<T1>
{
    private Func<T1> callback;
    private bool isRun;

    public RunnableFuture(Func<T1> arg1): base() 
    {
        this.callback = arg1;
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
        complete = true;
        isRun = true;
    }
}