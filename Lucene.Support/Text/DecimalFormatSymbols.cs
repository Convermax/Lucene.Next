using System.Globalization;

namespace Lucene.Support;

public class DecimalFormatSymbols
{
    internal CultureInfo Culture { get; }

    public DecimalFormatSymbols(IFormatProvider? locale)
    {
        Culture = locale as CultureInfo ?? CultureInfo.InvariantCulture;
    }

    public static DecimalFormatSymbols GetInstance(IFormatProvider? locale)
    {
        return new DecimalFormatSymbols(locale);
    }
}
