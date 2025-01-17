
namespace System;
public class TimeUnit
{
    public static TimeUnit MILLISECONDS { get; set; }
    public static TimeUnit SECONDS { get; set; }
    public static TimeUnit MINUTES { get; set; }
    public static TimeUnit NANOSECONDS { get; set; }
    public static TimeUnit HOURS { get; set; }

    public long Convert(long timeAllowed, TimeUnit mILLISECONDS)
    {
        throw new NotImplementedException();
    }

    public long ToMillis(long v)
    {
        throw new NotImplementedException();
    }

    public long ToNanos(int v)
    {
        throw new NotImplementedException();
    }

    public string ToSeconds(long v)
    {
        throw new NotImplementedException();
    }
}