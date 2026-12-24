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
        return DecimalFormat.FormatDouble(sizeMB, "#,##0.###", culture ?? CultureInfo.CurrentCulture, 3);
    }

    public virtual string Format(int value)
    {
        return value.ToString("#,##0.###", culture ?? CultureInfo.CurrentCulture);
    }
}
