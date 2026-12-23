
using System.Globalization;
using System.Numerics;

namespace J2N;
public class DecimalFormat:NumberFormat
{
    private string format;
    private bool parseBigDecimal;

    public DecimalFormat(string v, object value)
    {
        format = v;
    }

    public string Format(float v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }
    public string Format(int v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }
    public string Format(long v)
    {
        return v.ToString(format, CultureInfo.InvariantCulture);
    }



    public string Format(DummyNumber delta)
    {
        switch(delta.Value)
        {
            case long l:
                return l.ToString(format, CultureInfo.InvariantCulture);
            case double d:
                return d.ToString(format, CultureInfo.InvariantCulture);
            case BigInteger bi:
                return bi.ToString(format, CultureInfo.InvariantCulture);
        }
        throw new NotImplementedException(delta.Value.GetType().Name);
    }

    public DummyNumber Parse(string v)
    {
        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
        {
            return i;
        }
        if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            return l;
        }
        if (float.TryParse(v, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float f))
        {
            return f;
        }
        throw new NotImplementedException();
    }

    public void SetParseBigDecimal(bool v)
    {
        this.parseBigDecimal = v;
    }
}