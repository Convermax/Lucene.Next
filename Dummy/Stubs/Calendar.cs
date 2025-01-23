
namespace System;
public class Calendar
{
    public static int DAY_OF_MONTH { get; set; }
    public static int MONTH { get; set; }
    public static int HOUR_OF_DAY { get; set; }
    public static int MINUTE { get; set; }
    public static int SECOND { get; set; }
    public static int MILLISECOND { get; set; }

    public int this[int kind]
    {
        get
        {
            throw new NotImplementedException();
        }
        set
        {
            throw new NotImplementedException();
        }
    }

    public void SetTimeInMillis(long time)
    {
        throw new NotImplementedException();
    }

    public static Calendar GetInstance(TimeZone gMT, IFormatProvider? rOOT)
    {
        throw new NotImplementedException();
    }

    public long GetTimeInMillis()
    {
        throw new NotImplementedException();
    }

    public static Calendar GetInstance(TimeZoneInfo gMT, IFormatProvider? rOOT)
    {
        throw new NotImplementedException();
    }

    public Date GetTime()
    {
        throw new NotImplementedException();
    }

    public void Set(int v1, int v2, int v3, int v4, int v5, int v6)
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        throw new NotImplementedException();
    }

    public void Set(int v1, int v2, int v3)
    {
        throw new NotImplementedException();
    }
}