using System.Globalization;
using System.Numerics;

namespace Lucene.Support;

public class DecimalFormat : NumberFormat
{
    private readonly string format;
    private readonly CultureInfo culture;
    private readonly int maxFractionDigits;
    private bool parseBigDecimal;

    public DecimalFormat(string v, object value)
    {
        format = v;
        culture = value is DecimalFormatSymbols sym ? sym.Culture : value as CultureInfo ?? CultureInfo.InvariantCulture;
        maxFractionDigits = CountMaxFractionDigits(v);
    }

    private static int CountMaxFractionDigits(string pattern)
    {
        int dot = pattern.IndexOf('.');
        if (dot < 0)
            return 0;
        int count = 0;
        for (int i = dot + 1; i < pattern.Length; i++)
        {
            if (pattern[i] is '0' or '#')
                count++;
            else
                break;
        }
        return count;
    }

    internal static string FormatDouble(double v, string pattern, CultureInfo culture, int maxFracDigits)
    {
        if (double.IsNaN(v))
            return "NaN";
        if (double.IsPositiveInfinity(v))
            return "\u221E";
        if (double.IsNegativeInfinity(v))
            return "-\u221E";
        bool negZero = v == 0.0 && double.IsNegative(v);
        if (negZero)
            return culture.NumberFormat.NegativeSign + 0.0.ToString(pattern, culture);
        if (Math.Abs(v) < 7.9e28)
        {
            decimal r = Math.Round((decimal)v, maxFracDigits, MidpointRounding.ToEven);
            if (r == 0m && double.IsNegative(v))
                return culture.NumberFormat.NegativeSign + 0m.ToString(pattern, culture);
            return r.ToString(pattern, culture);
        }
        return Math.Round(v, maxFracDigits, MidpointRounding.ToEven).ToString(pattern, culture);
    }

    public override string Format(double v)
    {
        return FormatDouble(v, format, culture, maxFractionDigits);
    }

    public override string Format(int v)
    {
        return v.ToString(format, culture);
    }

    public string Format(Number delta)
    {
        switch (delta.Value)
        {
            case int i:
                return i.ToString(format, culture);
            case long l:
                return l.ToString(format, culture);
            case float f:
                return FormatDouble(f, format, culture, maxFractionDigits);
            case double d:
                return FormatDouble(d, format, culture, maxFractionDigits);
            case decimal m:
                return Math.Round(m, maxFractionDigits, MidpointRounding.ToEven).ToString(format, culture);
            case BigInteger bi:
                return bi.ToString(format, culture);
        }
        throw new NotImplementedException(delta.Value.GetType().Name);
    }

    public Number Parse(string v)
    {
        if (parseBigDecimal)
        {
            if (BigInteger.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bi))
            {
                return bi;
            }
            if (decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out var m))
            {
                return m;
            }
            if (double.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double d))
            {
                return d;
            }
            throw new ParseException(v, 0);
        }
        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
        {
            return i;
        }
        if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            return l;
        }
        if (BigInteger.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var big))
        {
            return big;
        }
        if (double.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out double dbl))
        {
            return dbl;
        }
        throw new ParseException(v, 0);
    }

    public void SetParseBigDecimal(bool v)
    {
        this.parseBigDecimal = v;
    }
}
