namespace Lucene.Support;

public static class DateTimeUtils
{
    public static DateTime AsMsDateTime(this long time)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime;
    }

    public static long GetTime(this DateTime time)
    {
        return ((DateTimeOffset)time.ToUniversalTime()).ToUnixTimeMilliseconds();
    }
}
