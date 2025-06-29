
namespace System;
public class TimeUnit
{
    private double gradation;

    public TimeUnit(double gradation)
    {
        this.gradation = gradation;
    }

    public static TimeUnit MILLISECONDS { get; set; } = new TimeUnit(1e-3);
    public static TimeUnit SECONDS { get; set; } = new TimeUnit(1);
    public static TimeUnit MINUTES { get; set; } = new TimeUnit(60);
    public static TimeUnit NANOSECONDS { get; set; } = new TimeUnit(1e-9);
    public static TimeUnit HOURS { get; set; } = new TimeUnit(60*60);
    public static TimeUnit DAYS { get; set; } = new TimeUnit(60 * 60);

    public long Convert(long timeAllowed, TimeUnit mILLISECONDS)
    {
        throw new NotImplementedException();
    }

    public long ToMillis(long v)
    {
        var seconds = v * gradation;
        return (long)Math.Ceiling(seconds * 1000);
    }

    public long ToNanos(long v)
    {
        var seconds = v * gradation;
        return (long)Math.Ceiling(seconds * 1000000000L);
    }

    public string ToSeconds(long v)
    {
        throw new NotImplementedException();
    }
}