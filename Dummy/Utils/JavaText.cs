using System;
using System.Globalization;

namespace J2N;

public static class JavaText
{
    public static string Format(bool value) => value ? "true" : "false";
    public static string Format(float value) => J2N.Numerics.Single.ToString(value, CultureInfo.InvariantCulture);
    public static string Format(double value) => J2N.Numerics.Double.ToString(value, CultureInfo.InvariantCulture);
    public static string Format(object? value) => value switch
    {
        null => "null",
        bool b => Format(b),
        float f => Format(f),
        double d => Format(d),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null"
    };
}
