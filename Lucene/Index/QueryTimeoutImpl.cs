namespace Lucene.Index;

/// <summary>
/// An implementation of <see cref="QueryTimeout"/> that can be used by the <see cref="ExitableDirectoryReader"/>
/// class to time out and exit out when a query takes a long time to rewrite.
/// </summary>
public class QueryTimeoutImpl /*: QueryTimeout*/
{
    /// <summary>
    /// The local variable to store the time beyond which, the processing should exit.
    /// </summary>
    private long? timeoutAt;
    /// <summary>
    /// Sets the time at which to time out by adding the given timeAllowed to the current time.
    /// </summary>
    /// <param name="timeAllowed">Number of milliseconds after which to time out. Use <c>long.MaxValue</c>
    ///     to effectively never time out.</param>
    public QueryTimeoutImpl(long timeAllowed)
    {
        if (timeAllowed < 0L)
        {
            timeAllowed = long.MaxValue;
        }

        timeoutAt = JavaSystem.NanoTime() + TimeUnit.Nanoseconds.Convert(timeAllowed, TimeUnit.Milliseconds);
    }

    /// <summary>
    /// Returns time at which to time out, in nanoseconds relative to the (JVM-specific) epoch for
    /// <c>System.NanoTime()</c>, to compare with the value returned by <c>nanoTime()</c>.
    /// </summary>
    public virtual long GetTimeoutAt()
    {
        return timeoutAt.Value;
    }

    /// <summary>
    /// Return true if <see cref="Reset()"/> has not been called and the elapsed time has exceeded the time
    /// allowed.
    /// </summary>
    public virtual bool ShouldExit()
    {
        return timeoutAt != null && JavaSystem.NanoTime() - timeoutAt > 0;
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
        return "timeoutAt: " + timeoutAt + " (System.nanoTime(): " + JavaSystem.NanoTime() + ")";
    }
}
