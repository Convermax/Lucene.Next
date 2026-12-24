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

    public static TimeUnit MILLISECONDS { get; } = new TimeUnit(1_000_000L, "MILLISECONDS");
    public static TimeUnit SECONDS { get; } = new TimeUnit(1_000_000_000L, "SECONDS");
    public static TimeUnit MINUTES { get; } = new TimeUnit(60 * 1_000_000_000L, "MINUTES");
    public static TimeUnit NANOSECONDS { get; } = new TimeUnit(1L, "NANOSECONDS");
    public static TimeUnit HOURS { get; } = new TimeUnit(60 * 60 * 1_000_000_000L, "HOURS");
    public static TimeUnit DAYS { get; } = new TimeUnit(24 * 60 * 60 * 1_000_000_000L, "DAYS");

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
        return MILLISECONDS.Convert(v, this);
    }

    public long ToNanos(long v)
    {
        return NANOSECONDS.Convert(v, this);
    }

    public long ToSeconds(long v)
    {
        return SECONDS.Convert(v, this);
    }

    public override string ToString() => name;
}
