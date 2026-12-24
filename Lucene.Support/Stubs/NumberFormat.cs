using System.Globalization;

namespace Lucene.Support;

public class NumberFormat
{
    private CultureInfo? culture;

    public NumberFormat(CultureInfo? culture)
    {
        this.culture = culture;
    }

    public NumberFormat()
    {
    }

    public static NumberFormat GetInstance(CultureInfo? culture)
    {
        return new NumberFormat(culture);
    }

    public virtual string Format(double sizeMB)
    {
        return Convert.ToString(sizeMB, culture);
    }

    public virtual string Format(float value)
    {
        return Convert.ToString(value, culture);
    }

    public virtual string Format(int value)
    {
        return Convert.ToString(value, culture);
    }

    public virtual string Format(long value)
    {
        return Convert.ToString(value, culture);
    }
}
