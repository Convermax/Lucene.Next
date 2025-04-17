
using System.Globalization;

namespace System;
public class DecimalFormat:NumberFormat
{
    private string format;

    public DecimalFormat(string v, object value)
    {
        format = v;
    }

    public string Format(float v)
    {
        throw new NotImplementedException();
    }
    public string Format(int v)
    {
        throw new NotImplementedException();
    }
    public string Format(long v)
    {
        return v.ToString(format);
    }



    public string Format(DummyNumber delta)
    {
        throw new NotImplementedException();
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
        throw new NotImplementedException();
    }
}