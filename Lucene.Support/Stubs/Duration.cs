namespace Lucene.Support;

public class Duration
{
    private const long NanosPerSecond = 1_000_000_000L;
    private readonly long seconds;
    private readonly int nanos;

    private Duration(long seconds, int nanos)
    {
        this.seconds = seconds;
        this.nanos = nanos;
    }

    public static Duration OfSeconds(long seconds)
    {
        return new Duration(seconds, 0);
    }

    public static Duration OfMillis(long millis)
    {
        var (quotient, remainder) = Math.DivRem(millis, 1000L);
        if (remainder < 0)
            return new Duration(quotient - 1, (int)(remainder + 1000) * 1_000_000);
        return new Duration(quotient, (int)remainder * 1_000_000);
    }

    public static Duration OfNanos(long nanos)
    {
        var (quotient, remainder) = Math.DivRem(nanos, NanosPerSecond);
        if (remainder < 0)
            return new Duration(quotient - 1, (int)(remainder + NanosPerSecond));
        return new Duration(quotient, (int)remainder);
    }

    public long ToNanos()
    {
        return checked((long)((Int128)seconds * NanosPerSecond + nanos));
    }

    public long ToMillis()
    {
        return checked(seconds * 1000L + nanos / 1_000_000);
    }

    public override string ToString()
    {
        return "PT" + (seconds + nanos / (decimal)NanosPerSecond).ToString("0.#########", System.Globalization.CultureInfo.InvariantCulture) + "S";
    }
}
