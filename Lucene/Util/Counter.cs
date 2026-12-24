namespace Lucene.Util;

/// <summary>
/// Simple counter class
/// </summary>
/// <remarks>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class Counter
{
    /// <summary>
    /// Adds the given delta to the counters current value
    /// </summary>
    /// <param name = "delta">the delta to add</param>
    /// <returns>the counters updated value</returns>
    public abstract long AddAndGet(long delta);
    /// <summary>
    /// Returns the counters current value
    /// </summary>
    /// <returns>the counters current value</returns>
    public abstract long Get();
    /// <summary>
    /// Returns a new counter. The returned counter is not thread-safe.
    /// </summary>
    public static Counter NewCounter()
    {
        return NewCounter(false);
    }

    /// <summary>
    /// Returns a new counter.
    /// </summary>
    /// <param name="threadSafe"><c>true</c> if the returned counter can be used by multiple threads
    ///     concurrently.</param>
    /// <returns>a new counter.</returns>
    public static Counter NewCounter(bool threadSafe)
    {
        return threadSafe ? new AtomicCounter() : new SerialCounter();
    }

    private sealed class SerialCounter : Counter
    {
        private long count = 0;
        public override long AddAndGet(long delta)
        {
            return count += delta;
        }

        public override long Get()
        {
            return count;
        }
    }

    private sealed class AtomicCounter : Counter
    {
        private readonly AtomicInt64 count = new AtomicInt64();
        public override long AddAndGet(long delta)
        {
            return count.AddAndGet(delta);
        }

        public override long Get()
        {
            return count.Get();
        }
    }
}
