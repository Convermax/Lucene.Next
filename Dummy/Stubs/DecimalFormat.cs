using System.Globalization;
using System.Numerics;
using J2N.Text;

namespace J2N;

public class DecimalFormat : NumberFormat
{
    private string format;
    private bool parseBigDecimal;

    public DecimalFormat(string v, object value)
    {
        format = v;
    }

    public override string Format(double v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }

    public override string Format(float v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }

    public override string Format(int v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }

    public override string Format(long v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }

    public string Format(DummyNumber delta)
    {
        switch (delta.Value)
        {
            case int i:
                return i.ToString(format, CultureInfo.InvariantCulture);
            case long l:
                return l.ToString(format, CultureInfo.InvariantCulture);
            case float f:
                return f.ToString(format, CultureInfo.InvariantCulture);
            case double d:
                return d.ToString(format, CultureInfo.InvariantCulture);
            case decimal m:
                return m.ToString(format, CultureInfo.InvariantCulture);
            case BigInteger bi:
                return bi.ToString(format, CultureInfo.InvariantCulture);
        }
        throw new NotImplementedException(delta.Value.GetType().Name);
    }

    public DummyNumber Parse(string v)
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
