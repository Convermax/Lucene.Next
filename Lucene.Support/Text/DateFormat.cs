using System.Globalization;

namespace Lucene.Support;

public abstract class DateFormat : ICloneable
{
    public const int Full = 0;
    public const int Long = 1;
    public const int Medium = 2;
    public const int Short = 3;

    public static DateFormat GetDateInstance(int style, CultureInfo? culture)
    {
        CultureInfo effective = culture ?? CultureInfo.CurrentCulture;
        string pattern = style is Full or Long
            ? effective.DateTimeFormat.LongDatePattern
            : effective.DateTimeFormat.ShortDatePattern;
        return new SimpleDateFormat(pattern, effective);
    }

    public abstract string Format(DateTime date);
    public abstract DateTime Parse(string dateString);
    public abstract void SetTimeZone(TimeZoneInfo tz);
    public abstract object Clone();
}
