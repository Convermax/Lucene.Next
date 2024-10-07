
namespace System;
public class SimpleDateFormat:ICloneable
{
    public SimpleDateFormat(string v, IFormatProvider? rOOT)
    {
    }

    public object Clone()
    {
        throw new NotImplementedException();
    }

    public string Format(Date date)
    {
        throw new NotImplementedException();
    }

    public Date Parse(string dateString)
    {
        throw new NotImplementedException();
    }

    public void SetTimeZone(TimeZoneInfo gMT)
    {
        throw new NotImplementedException();
    }
}