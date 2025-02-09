using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;

public class DummyNumber
{
    private readonly object b;

    private DummyNumber(object b)
    {
        this.b = b;
    }

    public float FloatValue()
    {
        if (b is float f)
        {
            return f;
        }
        throw new NotImplementedException();
    }
    public double DoubleValue()
    {
        if (b is double d)
        {
            return d;
        }
        throw new NotImplementedException();
    }
    public long LongValue()
    {
        if(b is long l)
        {
            return l;
        }
        throw new NotImplementedException();
    }
    public int IntValue()
    {
        if (b is int i)
        {
            return i;
        }
        if (b is long l)
        {
            return checked((int)l);
        }
        if (b is float f)
        {
            return checked((int)f);
        }
        if (b is double d)
        {
            return checked((int)d);
        }
        throw new NotImplementedException();
    }
    public static implicit operator int(DummyNumber f) => throw new NotImplementedException();
    public static implicit operator DummyNumber(int f) => new DummyNumber(f);
    public static implicit operator DummyNumber(long f) => new DummyNumber(f);
    public static implicit operator DummyNumber(float f) => new DummyNumber(f);
    public static implicit operator DummyNumber(double f) => new DummyNumber(f);
    public static implicit operator DummyNumber(BigInteger b) => new DummyNumber(b);

}
