using Lucene.Util;

namespace Lucene.Tests.Util;

/// <summary>
/// Lazily sets up a <see cref="TaskScheduler"/> shared by all tests in a suite.
/// </summary>
internal sealed class SharedExecutorService : IBeforeAfterCallback
{
    private int threadCount;
    // Just for sanity checks; we don't need full thread coordination here.
    private volatile bool active;
    private TaskScheduler scheduler;

    public void Before()
    {
        // Pick the thread count at start, for consistency.
        threadCount = TestUtil.NextInt(LuceneTestCaseParent.Random(), 1, 2);
        active = true;
    }

    public void After()
    {
        scheduler = null;
        active = false;
    }

    /// <summary>
    /// Returns the shared scheduler. Must be called within the before-after scope.
    /// </summary>
    public TaskScheduler Get()
    {
        lock (this)
        {
            if (!active)
            {
                throw new InvalidOperationException("Shared scheduler is not available outside of the suite scope.");
            }

            scheduler ??= new LimitedConcurrencyTaskScheduler(threadCount);
            return scheduler;
        }
    }
}
