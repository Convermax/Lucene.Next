namespace Lucene.Support;

public class DateTimeFormatterBuilder
{
    private bool strict;
    private bool caseInsensitive;
    private string format = "";

    public DateTimeFormatterBuilder AppendPattern(string v)
    {
        this.format = v;
        return this;
    }

    public DateTimeFormatterBuilder ParseCaseInsensitive()
    {
        this.caseInsensitive = true;
        return this;
    }

    public DateTimeFormatterBuilder ParseStrict()
    {
        this.strict = true;
        return this;
    }

    public DateTimeFormatter ToFormatter(IFormatProvider? locale)
    {
        return new DateTimeFormatter(locale, strict, caseInsensitive, format);
    }
}
