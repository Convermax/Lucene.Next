using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace System;

public class Executors
{
    public static ExecutorService NewCachedThreadPool(ThreadFactory threadFactory)
    {
        return new ThreadPoolExecutor(threadFactory);
    }

    public static ExecutorService? NewFixedThreadPool(int threadCount, ThreadFactory threadFactory)
    {
        return new ThreadPoolExecutor(threadCount, threadFactory);
    }
}
