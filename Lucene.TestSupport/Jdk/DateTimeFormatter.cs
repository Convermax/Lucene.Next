using System.Globalization;

namespace Lucene.Support;

public class DateTimeFormatter
{
    private IFormatProvider? rOOT;
    private bool strict;
    private bool caseInsensitive;
    private readonly string format;

    public DateTimeFormatter(IFormatProvider? locale, bool strict, bool caseInsensitive, string format)
    {
        this.rOOT = locale;
        this.strict = strict;
        this.caseInsensitive = caseInsensitive;
        this.format = format.Replace("u", "y").Replace("S", "F").Replace("[", string.Empty).Replace("]", string.Empty);
    }

    public T Parse<T>(string s, Func<DateTime, T> value)
    {
        if (!strict)
            throw new NotImplementedException();
        if (!caseInsensitive)
            throw new NotImplementedException();
        var style = DateTimeStyles.AssumeLocal;
        var date = DateTime.ParseExact(s, format, rOOT, style);
        return value(date);
    }
}
