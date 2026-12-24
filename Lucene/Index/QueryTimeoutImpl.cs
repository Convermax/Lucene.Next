using J2N;

namespace Lucene.Index;

public class QueryTimeoutImpl /*: QueryTimeout*/
{
    /// <summary>
    /// The local variable to store the time beyond which, the processing should exit.
    /// </summary>
    private long? timeoutAt;
    /// <summary>
    /// Sets the time at which to time out by adding the given timeAllowed to the current time.
    /// </summary>
    /// <param name = "timeAllowed">Number of milliseconds after which to time out. Use {@code long.MaxValue}
    ///     to effectively never time out.</param>
    public QueryTimeoutImpl(long timeAllowed)
    {
        if (timeAllowed < 0L)
        {
            timeAllowed = long.MaxValue;
        }

        timeoutAt = DummySystem.NanoTime() + TimeUnit.NANOSECONDS.Convert(timeAllowed, TimeUnit.MILLISECONDS);
    }

    /// <summary>
    /// Returns time at which to time out, in nanoseconds relative to the (JVM-specific) epoch for
    /// {@link System#nanoTime()}, to compare with the value returned by {@code nanoTime()}.
    /// </summary>
    public virtual long GetTimeoutAt()
    {
        return timeoutAt.Value;
    }

    /// <summary>
    /// Return true if {@link #reset()} has not been called and the elapsed time has exceeded the time
    /// allowed.
    /// </summary>
    public virtual bool ShouldExit()
    {
        return timeoutAt != null && DummySystem.NanoTime() - timeoutAt > 0;
    }

    /// <summary>
    /// Reset the timeout value.
    /// </summary>
    public virtual void Reset()
    {
        timeoutAt = null;
    }

    public override string ToString()
    {
        return "timeoutAt: " + timeoutAt + " (System.nanoTime(): " + DummySystem.NanoTime() + ")";
    }
}
