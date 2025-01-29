
using J2N;

namespace System;
public class Instant
{
    private DateTime now;

    public Instant(DateTime now)
    {
        this.now = now;
    }

    public static Instant Now()
    {
        return new Instant(DateTime.Now);
    }

    public Instant Minus(TimeSpan value)
    {
        throw new NotImplementedException();
    }

    public long ToEpochMilli()
    {
        return now.GetMillisecondsSinceUnixEpoch();
    }
}