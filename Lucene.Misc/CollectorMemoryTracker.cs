using Lucene.Misc.Util;

namespace Lucene.Misc;

/// <summary>
/// Default implementation of <c>MemoryTracker</c> that tracks allocations and allows setting a
/// memory limit per collector
/// </summary>
public class CollectorMemoryTracker : IMemoryTracker
{
    private readonly string name;
    private readonly AtomicInt64 memoryUsage;
    private readonly long memoryLimit;
    public CollectorMemoryTracker(string name, long memoryLimit)
    {
        this.name = name;
        this.memoryUsage = new AtomicInt64();
        this.memoryLimit = memoryLimit;
    }

    public virtual void UpdateBytes(long bytes)
    {
        long currentMemoryUsage = memoryUsage.AddAndGet(bytes);
        if (currentMemoryUsage > memoryLimit)
        {
            throw new InvalidOperationException("Memory limit exceeded for " + name);
        }

        if (currentMemoryUsage < 0)
        {
            throw new InvalidOperationException("Illegal Memory State for " + name);
        }
    }

    public virtual long GetBytes()
    {
        return memoryUsage.Get();
    }
}
