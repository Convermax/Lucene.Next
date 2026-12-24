using System.Globalization;

namespace Lucene.Support;

public class DecimalFormatSymbols
{
    internal CultureInfo Culture { get; }

    public DecimalFormatSymbols(IFormatProvider? rOOT)
    {
        Culture = rOOT as CultureInfo ?? CultureInfo.InvariantCulture;
    }

    public static DecimalFormatSymbols GetInstance(IFormatProvider? rOOT)
    {
        return new DecimalFormatSymbols(rOOT);
    }
}
