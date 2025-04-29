
using System.Globalization;
using System.Numerics;

namespace System;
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
        return v.ToString(format);
    }
    public string Format(int v)
    {
        return v.ToString(format);
    }
    public string Format(long v)
    {
        return v.ToString(format);
    }



    public string Format(DummyNumber delta)
    {
        switch(delta.Value)
        {
            case long l:
                return l.ToString(format);
            case double d:
                return d.ToString(format);
            case BigInteger bi:
                return bi.ToString(format);
        }
        throw new NotImplementedException(delta.Value.GetType().Name);
    }

    public DummyNumber Parse(string v)
    {
        if(int.TryParse(v, out var i))
        {
            return i;
        }
        if (long.TryParse(v, out long l))
        {
            return l;
        }
        if (float.TryParse(v, out float f))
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