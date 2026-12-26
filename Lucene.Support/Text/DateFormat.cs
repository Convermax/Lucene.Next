using System.Globalization;
using System.Text.RegularExpressions;

namespace Lucene.Support;

public abstract class DateFormat : ICloneable
{
    public const int Full = 0;
    public const int Long = 1;
    public const int Medium = 2;
    public const int Short = 3;
    public const int Default = Medium;

    public static DateFormat GetDateInstance(int style, CultureInfo? culture)
    {
        if (style < Full || style > Short)
            throw new ArgumentException($"Illegal date style {style}");

        CultureInfo effective = culture ?? CultureInfo.CurrentCulture;
        string pattern;
        if (effective.Name.Length == 0)
        {
            pattern = style switch
            {
                Full => "y MMM d, ddd",
                Long => "y MMM d",
                Medium => "y MMM d",
                _ => "y-MM-dd",
            };
        }
        else if (effective.Name.Equals("en-US", StringComparison.OrdinalIgnoreCase))
        {
            pattern = style switch
            {
                Full => "dddd, MMMM d, yyyy",
                Long => "MMMM d, yyyy",
                Medium => "MMM d, yyyy",
                _ => "M/d/yy",
            };
        }
        else
        {
            pattern = style switch
            {
                Full => effective.DateTimeFormat.LongDatePattern,
                Long => StripWeekday(effective.DateTimeFormat.LongDatePattern),
                Medium => MediumPattern(effective),
                _ => effective.DateTimeFormat.ShortDatePattern,
            };
        }

        return new SimpleDateFormat(pattern, effective);
    }

    private static string StripWeekday(string pattern)
    {
        string stripped = Regex.Replace(pattern, @"(?:dddd|ddd)(?:\s*,\s*|\s+)|(?:\s*,\s*|\s+)(?:dddd|ddd)", "");
        return stripped.Trim();
    }

    private static string MediumPattern(CultureInfo culture)
    {
        string longNoDay = StripWeekday(culture.DateTimeFormat.LongDatePattern);
        return longNoDay.Contains("MMMM", StringComparison.Ordinal)
            ? longNoDay.Replace("MMMM", "MMM", StringComparison.Ordinal)
            : culture.DateTimeFormat.ShortDatePattern;
    }

    public virtual bool IsLenient { get; protected set; } = true;

    public virtual void SetLenient(bool lenient)
    {
        IsLenient = lenient;
    }

    public abstract string Format(DateTime date);
    public abstract DateTime Parse(string dateString);

    /// <summary>
    /// As <see cref="Parse"/>, but returns false if the text is not a date, which is no error where a text only might be one.
    /// </summary>
    public abstract bool TryParse(string? dateString, out DateTime date);

    public abstract void SetTimeZone(TimeZoneInfo tz);
    public abstract object Clone();
}
