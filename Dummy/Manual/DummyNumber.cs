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
        throw new NotImplementedException();
    }
    public double DoubleValue()
    {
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
        throw new NotImplementedException();
    }
    public static implicit operator int(DummyNumber f) => throw new NotImplementedException();
    public static implicit operator DummyNumber(int f) => new DummyNumber(f);
    public static implicit operator DummyNumber(long f) => new DummyNumber(f);
    public static implicit operator DummyNumber(float f) => new DummyNumber(f);
    public static implicit operator DummyNumber(double f) => new DummyNumber(f);
    public static implicit operator DummyNumber(BigInteger b) => throw new NotImplementedException();

}
