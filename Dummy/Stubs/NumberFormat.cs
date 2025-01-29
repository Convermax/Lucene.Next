
using System.Globalization;

namespace System;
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

    public string Format(double sizeMB)
    {
        return Convert.ToString(sizeMB, culture);
    }
}