namespace Lucene.Support;

public class TimeUnit
{
    private readonly long nanos;
    private readonly string name;

    private TimeUnit(long nanos, string name)
    {
        this.nanos = nanos;
        this.name = name;
    }

    public static TimeUnit Milliseconds { get; } = new TimeUnit(1_000_000L, "MILLISECONDS");
    public static TimeUnit Seconds { get; } = new TimeUnit(1_000_000_000L, "SECONDS");
    public static TimeUnit Minutes { get; } = new TimeUnit(60 * 1_000_000_000L, "MINUTES");
    public static TimeUnit Nanoseconds { get; } = new TimeUnit(1L, "NANOSECONDS");
    public static TimeUnit Hours { get; } = new TimeUnit(60 * 60 * 1_000_000_000L, "HOURS");
    public static TimeUnit Days { get; } = new TimeUnit(24 * 60 * 60 * 1_000_000_000L, "DAYS");

    public long Convert(long sourceDuration, TimeUnit sourceUnit)
    {
        if (sourceUnit.nanos < nanos)
            return sourceDuration / (nanos / sourceUnit.nanos);

        var scale = sourceUnit.nanos / nanos;
        if (sourceDuration > long.MaxValue / scale)
            return long.MaxValue;
        if (sourceDuration < -(long.MaxValue / scale))
            return long.MinValue;
        return sourceDuration * scale;
    }

    public long ToMillis(long v)
    {
        return Milliseconds.Convert(v, this);
    }

    public long ToNanos(long v)
    {
        return Nanoseconds.Convert(v, this);
    }

    public long ToSeconds(long v)
    {
        return Seconds.Convert(v, this);
    }

    public override string ToString() => name;
}
