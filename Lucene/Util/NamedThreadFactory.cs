namespace Lucene.Util;

/// <summary>
/// A default <see cref="ThreadFactory"/> implementation that accepts the name prefix of the created
/// threads as a constructor argument. Otherwise, this factory yields the same semantics as the
/// thread factory returned by <c>Executors.DefaultThreadFactory()</c>.
/// </summary>
public class NamedThreadFactory : ThreadFactory
{
    private static readonly AtomicInt32 threadPoolNumber = new AtomicInt32(1);
    private readonly ThreadGroup group;
    private readonly AtomicInt32 threadNumber = new AtomicInt32(1);
    private static readonly string NAME_PATTERN = "{0}-{1}-thread";
    private readonly string threadNamePrefix;
    /// <summary>
    /// Creates a new <see cref="NamedThreadFactory"/> instance
    /// </summary>
    /// <param name="threadNamePrefix">the name prefix assigned to each thread created.</param>
    public NamedThreadFactory(string threadNamePrefix)
    {
        group = GetThreadGroup();
        this.threadNamePrefix = String.Format(Locale.ROOT, NAME_PATTERN, CheckPrefix(threadNamePrefix), threadPoolNumber.GetAndIncrement());
    }

    private static ThreadGroup GetThreadGroup()
    {
        return Thread.CurrentThread.GetThreadGroup();
    }

    private static string CheckPrefix(string prefix)
    {
        return prefix == null || prefix.Length == 0 ? "Lucene" : prefix;
    }

    /// <summary>
    /// Creates a new <see cref="ThreadWrapper"/>
    /// </summary>
    /// <remarks>@seejava.util.concurrent.ThreadFactory#newThread(java.lang.Runnable)</remarks>
    public override ThreadWrapper NewThread(Runnable r)
    {
        ThreadWrapper t = new ThreadWrapper(group, r, String.Format(Locale.ROOT, "{0}-{1}", this.threadNamePrefix, threadNumber.GetAndIncrement()), 0);
        t.SetDaemon(false);
        t.SetPriority(ThreadPriority.Normal);
        return t;
    }
}
