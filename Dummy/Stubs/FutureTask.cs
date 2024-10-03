
namespace System;
public class FutureTask<T>: RunnableFuture<T>
{
    private Func<T> arg1;

    public FutureTask(Func<T> arg1)
    {
        this.arg1 = arg1;
    }
}