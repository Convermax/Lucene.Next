
namespace System;
public class DecimalFormatSymbols
{
    public DecimalFormatSymbols(IFormatProvider? rOOT)
    {
    }

    public static DecimalFormatSymbols GetInstance(IFormatProvider? rOOT)
    {
        return new DecimalFormatSymbols(rOOT);
    }
}