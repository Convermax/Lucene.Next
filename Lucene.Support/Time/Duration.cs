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

    public long ToNanos()
    {
        return checked((long)((Int128)seconds * NanosPerSecond + nanos));
    }

    public long ToMillis()
    {
        return checked((long)((Int128)seconds * 1000 + nanos / 1_000_000));
    }

    public override bool Equals(object? obj)
    {
        return obj is Duration other && seconds == other.seconds && nanos == other.nanos;
    }

    public override int GetHashCode()
    {
        return unchecked(((int)(seconds ^ (seconds >>> 32))) + 51 * nanos);
    }

    public override string ToString()
    {
        if (seconds == 0 && nanos == 0)
            return "PT0S";
        long effectiveTotalSecs = seconds;
        if (seconds < 0 && nanos > 0)
            effectiveTotalSecs++;
        long hours = effectiveTotalSecs / 3600;
        int minutes = (int)((effectiveTotalSecs % 3600) / 60);
        int secs = (int)(effectiveTotalSecs % 60);
        var buf = new System.Text.StringBuilder(24);
        buf.Append("PT");
        if (hours != 0)
            buf.Append(hours).Append('H');
        if (minutes != 0)
            buf.Append(minutes).Append('M');
        if (secs == 0 && nanos == 0 && buf.Length > 2)
            return buf.ToString();
        if (seconds < 0 && nanos > 0)
        {
            if (secs == 0)
                buf.Append("-0");
            else
                buf.Append(secs);
        }
        else
        {
            buf.Append(secs);
        }
        if (nanos > 0)
        {
            int pos = buf.Length;
            if (seconds < 0)
                buf.Append(2 * NanosPerSecond - nanos);
            else
                buf.Append(nanos + NanosPerSecond);
            while (buf[buf.Length - 1] == '0')
                buf.Length--;
            buf[pos] = '.';
        }
        buf.Append('S');
        return buf.ToString();
    }
}
