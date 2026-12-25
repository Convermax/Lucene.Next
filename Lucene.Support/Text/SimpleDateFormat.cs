using System.Globalization;

namespace Lucene.Support;

public class SimpleDateFormat : ICloneable
{
    private readonly string format;
    private readonly IFormatProvider? provider;
    private TimeZoneInfo tz = TimeZoneInfo.Local;
    internal static readonly TimeZoneInfo Gmt = TimeZoneInfo.FindSystemTimeZoneById("GMT");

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
        DateTime utc = date.Kind == DateTimeKind.Utc ? date : date.ToUniversalTime();
        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz).ToString(format, provider);
    }

    public DateTime Parse(string dateString)
    {
        try
        {
            var dt = DateTime.ParseExact(dateString, format, provider, DateTimeStyles.None);
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified), tz);
        }
        catch (FormatException e)
        {
            throw new ParseException(e.Message, 0, e);
        }
    }

    public void SetTimeZone(TimeZoneInfo tz)
    {
        this.tz = tz;
    }
}
