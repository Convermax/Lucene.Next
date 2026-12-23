using J2N;
using J2N.Threading;
using Lucene.Util;
using System;

namespace Lucene.Tests.Util;

/// <summary>
/// Lazily sets up and shuts down an {@link ExecutorService} shared by all tests in a suite.
/// </summary>
internal sealed class SharedExecutorService : BeforeAfterCallback
{
    private int threadCount;
    // Just for sanity checks; we don't need full thread coordination here.
    private volatile bool active;
    private ExecutorService executor;

    public void Before()
    {
        // Pick the thread count at start, for consistency.
        threadCount = TestUtil.NextInt(LuceneTestCaseParent.Random(), 1, 2);
        active = true;
    }

    public void After()
    {
        if (executor != null)
        {
            TestUtil.ShutdownExecutorService(executor);
        }

        executor = null;
        active = false;
    }

    /// <summary>
    /// Returns the shared executor. Must be called within the before-after scope.
    /// </summary>
    public ExecutorService Get()
    {
        lock (this)
        {
            if (!active)
            {
                throw new InvalidOperationException("Shared executor is not available outside of the suite scope.");
            }

            if (executor == null)
            {
                executor = new ThreadPoolExecutor(threadCount, threadCount, 0L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), new NamedThreadFactory("LuceneTestCase"));
                // uncomment to intensify LUCENE-3840
                // executor.prestartAllCoreThreads();
            }

            return executor;
        }
    }
}
