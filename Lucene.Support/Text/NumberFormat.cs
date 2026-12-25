using System.Globalization;

namespace Lucene.Support;

public class NumberFormat
{
    private readonly CultureInfo? culture;
    private readonly bool integerOnly;

    public NumberFormat(CultureInfo? culture) : this(culture, false)
    {
    }

    private NumberFormat(CultureInfo? culture, bool integerOnly)
    {
        this.culture = culture;
        this.integerOnly = integerOnly;
    }

    public NumberFormat()
    {
    }

    protected CultureInfo EffectiveCulture => culture ?? CultureInfo.CurrentCulture;

    public static NumberFormat GetInstance(CultureInfo? culture)
    {
        return new NumberFormat(culture);
    }

    public static NumberFormat GetNumberInstance(CultureInfo? culture)
    {
        return new NumberFormat(culture);
    }

    public static NumberFormat GetIntegerInstance(CultureInfo? culture)
    {
        return new NumberFormat(culture, true);
    }

    public string Format(double value) => Format((Number)value);

    public string Format(float value) => Format((Number)value);

    public string Format(int value) => Format((Number)value);

    public string Format(long value) => Format((Number)value);

    /// <summary>
    /// The one to override: the others end here, whatever type a caller has.
    /// </summary>
    public virtual string Format(Number value)
    {
        return integerOnly ? DecimalFormat.Format(value, "#,##0", 0, EffectiveCulture) : DecimalFormat.Format(value, "#,##0.###", 3, EffectiveCulture);
    }

    public virtual Number Parse(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ParseException(source ?? "", 0);
        }

        string text = source.Trim();
        CultureInfo provider = EffectiveCulture;
        if (integerOnly)
        {
            if (long.TryParse(text, NumberStyles.Integer | NumberStyles.AllowThousands, provider, out long l))
            {
                return l;
            }

            if (double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out double d) && double.IsFinite(d))
            {
                return (long)d;
            }

            throw new ParseException(source, 0);
        }

        if (long.TryParse(text, NumberStyles.Integer | NumberStyles.AllowThousands, provider, out long longVal))
        {
            return longVal;
        }

        if (double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, provider, out double doubleVal))
        {
            return doubleVal;
        }

        throw new ParseException(source, 0);
    }

    public override bool Equals(object? obj)
    {
        return obj is NumberFormat other
            && GetType() == other.GetType()
            && integerOnly == other.integerOnly
            && Equals(culture, other.culture);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), culture, integerOnly);
    }
}
