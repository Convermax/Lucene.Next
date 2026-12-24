using System.Globalization;

namespace Lucene.Support;

public class GregorianCalendar : Calendar
{
    public GregorianCalendar(CultureInfo tz, Locale? locale)
        : base(tz is not null && tz.Name.Equals("gmt", StringComparison.OrdinalIgnoreCase)
            ? TimeZoneInfo.Utc
            : TimeZoneInfo.Local)
    {
    }
}
