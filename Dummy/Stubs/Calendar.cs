
using J2N;
using System.Globalization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace J2N;
public class Calendar
{
    private DateTime? dt;
    public const int DAY_OF_MONTH = 1;
    public const int MONTH = 2;
    public const int HOUR_OF_DAY = 3;
    public const int MINUTE = 4;
    public const int SECOND = 5;
    public const int MILLISECOND = 6;

    public int this[int kind]
    {
        get
        {
            throw new NotImplementedException();
        }
        set
        {
            var old = dt.Value;
            switch (kind)
            {
                case MINUTE:
                    dt = new DateTime(old.Year, old.Month, old.Day, old.Hour, value, old.Second, old.Millisecond, DateTimeKind.Utc);
                    break;
                case SECOND:
                    dt = new DateTime(old.Year, old.Month, old.Day, old.Hour, old.Minute, value, old.Millisecond, DateTimeKind.Utc);
                    break;
                case MILLISECOND:
                    dt = new DateTime(old.Year, old.Month, old.Day, old.Hour, old.Minute, old.Second, value, DateTimeKind.Utc);
                    break;
                case HOUR_OF_DAY:
                    dt = new DateTime(old.Year, old.Month, old.Day, value, old.Minute, old.Second, old.Millisecond, DateTimeKind.Utc);
                    break;
                case MONTH:
                    dt = new DateTime(old.Year, value+1, old.Day, old.Hour, old.Minute, old.Second, old.Millisecond, DateTimeKind.Utc);
                    break;
                case DAY_OF_MONTH:
                    dt = new DateTime(old.Year, old.Month, value, old.Hour, old.Minute, old.Second, old.Millisecond, DateTimeKind.Utc);
                    break;


            }
        }
    }

    public void SetTimeInMillis(long time)
    {
        dt = DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime;
    }

    public static Calendar GetInstance(TimeZone gMT, IFormatProvider? rOOT)
    {
        throw new NotImplementedException();
    }

    public long GetTimeInMillis()
    {
        return dt.Value.ToUniversalTime().GetMillisecondsSinceUnixEpoch();
    }

    public static Calendar GetInstance(TimeZoneInfo gMT, IFormatProvider? rOOT)
    {
        return new Calendar();
    }

    public DateTime GetTime()
    {
        return dt.Value;
    }

    public void Set(int v1, int v2, int v3, int v4, int v5, int v6)
    {
        dt = new DateTime(v1, v2+1, v3, v4, v5, v6, DateTimeKind.Utc);
    }

    public void Clear()
    {
        dt = null;
    }

    public void Set(int v1, int v2, int v3)
    {
        dt = new DateTime(v1, v2+1, v3,0,0,0, DateTimeKind.Utc);
    }

    public void SetTime(DateTime d2)
    {
        throw new NotImplementedException();
    }
}