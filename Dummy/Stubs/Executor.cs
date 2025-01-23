
namespace System;
public class Executor:IDisposable
{
    public void Dispose()
    {
        throw new NotImplementedException();
    }

    public virtual void Execute(Runnable work)
    {
        throw new NotImplementedException();
    }
    public void Execute(FutureTask<DummyVoid> work)
    {
        throw new NotImplementedException();
    }
}