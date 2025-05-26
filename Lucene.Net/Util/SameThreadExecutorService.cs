using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public sealed class SameThreadExecutorService : AbstractExecutorService
{
    private volatile bool shutdown;
    public void Execute(Runnable command)
    {
        CheckShutdown();
        command.Run();
    }

    public IList<Runnable> ShutdownNow()
    {
        Shutdown();
        return Collections.EmptyList();
    }

    public void Shutdown()
    {
        this.shutdown = true;
    }

    public bool IsTerminated()
    {
        // Simplified: we don't check for any threads hanging in execute (we could
        // introduce an atomic counter, but there seems to be no point).
        return shutdown == true;
    }

    public bool IsShutdown()
    {
        return shutdown == true;
    }

    public bool AwaitTermination(long timeout, TimeUnit unit)
    {
        // See comment in isTerminated();
        return true;
    }

    private void CheckShutdown()
    {
        if (shutdown)
        {
            throw new RejectedExecutionException("Executor is shut down.");
        }
    }
}