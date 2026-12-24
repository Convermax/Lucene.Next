using System.Globalization;

namespace Lucene.Support;

public class Instant
{
    private DateTime now;

    public Instant(DateTime now)
    {
        this.now = now;
    }

    public static Instant Now()
    {
        return new Instant(DateTime.UtcNow);
    }

    public Instant Minus(TimeSpan value)
    {
        return new Instant(now.Subtract(value));
    }

    public long ToEpochMilli()
    {
        return new DateTimeOffset(now).ToUnixTimeMilliseconds();
    }

    public override string ToString()
    {
        DateTime utc = now.Kind == DateTimeKind.Utc ? now : now.ToUniversalTime();
        string baseText = utc.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        int nanos = (int)(utc.Ticks % TimeSpan.TicksPerSecond) * 100;
        if (nanos == 0)
            return baseText + "Z";
        if (nanos % 1_000_000 == 0)
            return $"{baseText}.{(nanos / 1_000_000).ToString("D3", CultureInfo.InvariantCulture)}Z";
        if (nanos % 1_000 == 0)
            return $"{baseText}.{(nanos / 1_000).ToString("D6", CultureInfo.InvariantCulture)}Z";
        return $"{baseText}.{nanos.ToString("D9", CultureInfo.InvariantCulture)}Z";
    }
}
