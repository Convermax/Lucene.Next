using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public class ForkJoinPool: Executor
{
    public ForkJoinPool(int concurrency, Func<object, ForkJoinWorkerThread> value1, object value2, bool v)
    {
    }

    public override void Execute(Runnable work)
    {
        throw new NotImplementedException();
    }

    public void Shutdown()
    {
        throw new NotImplementedException();
    }
}

public class ForkJoinWorkerThread
{
    public ForkJoinWorkerThread(object p)
    {
    }
}