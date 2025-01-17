
namespace System;
public class Executor
{
    public virtual void Execute(Runnable work)
    {
        throw new NotImplementedException();
    }
    public void Execute(FutureTask<DummyVoid> work)
    {
        throw new NotImplementedException();
    }
}