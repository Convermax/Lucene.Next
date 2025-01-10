
namespace System;
public class DecimalFormat:NumberFormat
{
    public DecimalFormat(string v, object value)
    {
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
        throw new NotImplementedException();
    }



    public string Format(DummyNumber delta)
    {
        throw new NotImplementedException();
    }

    public DummyNumber Parse(string v)
    {
        throw new NotImplementedException();
    }

    public void SetParseBigDecimal(bool v)
    {
        throw new NotImplementedException();
    }
}