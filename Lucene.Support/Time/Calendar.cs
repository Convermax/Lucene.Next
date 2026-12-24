namespace Lucene.Support;

public class Calendar
{
    private readonly TimeZoneInfo tz;
    private readonly bool isUtc;
    private DateTime dt;
    public const int DAY_OF_MONTH = 1;
    public const int MONTH = 2;
    public const int HOUR_OF_DAY = 3;
    public const int MINUTE = 4;
    public const int SECOND = 5;
    public const int MILLISECOND = 6;

    public Calendar() : this(TimeZoneInfo.Local)
    {
    }

    protected Calendar(TimeZoneInfo tz)
    {
        this.tz = tz;
        isUtc = tz.BaseUtcOffset == TimeSpan.Zero && !tz.SupportsDaylightSavingTime;
        dt = DateTime.UtcNow;
    }

    private DateTime ToWall() => isUtc ? dt : TimeZoneInfo.ConvertTimeFromUtc(dt, tz);

    private DateTime FromWall(DateTime wall) =>
        isUtc ? DateTime.SpecifyKind(wall, DateTimeKind.Utc) : TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(wall, DateTimeKind.Unspecified), tz);

    public int this[int kind]
    {
        set
        {
            var old = ToWall();
            DateTime updated = kind switch
            {
                MINUTE => new DateTime(old.Year, old.Month, old.Day, old.Hour, 0, old.Second, old.Millisecond, DateTimeKind.Unspecified).AddMinutes(value),
                SECOND => new DateTime(old.Year, old.Month, old.Day, old.Hour, old.Minute, 0, old.Millisecond, DateTimeKind.Unspecified).AddSeconds(value),
                MILLISECOND => new DateTime(old.Year, old.Month, old.Day, old.Hour, old.Minute, old.Second, 0, DateTimeKind.Unspecified).AddMilliseconds(value),
                HOUR_OF_DAY => new DateTime(old.Year, old.Month, old.Day, 0, old.Minute, old.Second, old.Millisecond, DateTimeKind.Unspecified).AddHours(value),
                MONTH => new DateTime(old.Year, 1, 1, old.Hour, old.Minute, old.Second, old.Millisecond, DateTimeKind.Unspecified).AddMonths(value).AddDays(old.Day - 1),
                DAY_OF_MONTH => new DateTime(old.Year, old.Month, 1, old.Hour, old.Minute, old.Second, old.Millisecond, DateTimeKind.Unspecified).AddDays(value - 1),
                _ => old,
            };
            dt = FromWall(updated);
        }
    }

    public void SetTimeInMillis(long time)
    {
        dt = DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime;
    }

    public long GetTimeInMillis()
    {
        return new DateTimeOffset(dt.ToUniversalTime()).ToUnixTimeMilliseconds();
    }

    public static Calendar GetInstance(TimeZoneInfo zone, IFormatProvider? locale)
    {
        return new Calendar(zone ?? TimeZoneInfo.Local);
    }

    public DateTime GetTime()
    {
        return tz.Equals(TimeZoneInfo.Local) ? dt.ToLocalTime() : dt;
    }

    public void Set(int v1, int v2, int v3, int v4, int v5, int v6)
    {
        var wall = new DateTime(v1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
            .AddMonths(v2)
            .AddDays(v3 - 1)
            .AddHours(v4)
            .AddMinutes(v5)
            .AddSeconds(v6);
        dt = FromWall(wall);
    }

    public void Clear()
    {
        dt = FromWall(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
    }

    public void Set(int v1, int v2, int v3)
    {
        Set(v1, v2, v3, 0, 0, 0);
    }

    public void SetTime(DateTime d2)
    {
        dt = d2.Kind == DateTimeKind.Utc ? d2 : d2.ToUniversalTime();
    }
}
