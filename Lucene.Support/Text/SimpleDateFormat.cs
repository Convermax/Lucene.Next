using System.Globalization;

namespace Lucene.Support;

public class SimpleDateFormat : ICloneable
{
    private readonly string format;
    private readonly IFormatProvider? provider;
    private TimeZoneInfo tz;
    internal static readonly TimeZoneInfo GMT = TimeZoneInfo.FindSystemTimeZoneById("GMT");

    public SimpleDateFormat(string format, IFormatProvider? provider)
    {
        this.format = format;
        this.provider = provider;
    }

    public object Clone()
    {
        var res = new SimpleDateFormat(format, provider);
        res.tz = this.tz;
        return res;
    }

    public string Format(DateTime date)
    {
        return date.ToString(format, provider);
    }

    public DateTime Parse(string dateString)
    {
        if (tz != GMT)
            throw new NotImplementedException();
        var dt = DateTime.ParseExact(dateString, format, provider, DateTimeStyles.AssumeUniversal);
        return dt.ToUniversalTime();
    }

    public void SetTimeZone(TimeZoneInfo tz)
    {
        this.tz = tz;
    }
}
