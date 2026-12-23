using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;
using System.Globalization;

namespace System;

public class DummyNumber: IComparable<DummyNumber>
{
    private readonly object b;
    internal object Value => b;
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
        if(b is long l)
        {
            return l;
        }
        if(b is double d)
        {
            return (float)d;
        }
        if (b is int i)
        {
            return i;
        }
        if (b is decimal m)
        {
            return (float)m;
        }
        if (b is BigInteger bi)
        {
            return (float)bi;
        }
        throw new NotImplementedException(b.GetType().Name);
    }
    public double DoubleValue()
    {
        if (b is double d)
        {
            return d;
        }
        if (b is float f)
        {
            return f;
        }
        if (b is long l)
        {
            return l;
        }
        if (b is int i)
        {
            return i;
        }
        if (b is decimal m)
        {
            return (double)m;
        }
        if (b is BigInteger bi)
        {
            return (double)bi;
        }
        throw new NotImplementedException(b.GetType().Name);
    }
    public long LongValue()
    {
        if (b is long l)
        {
            return l;
        }
        if(b is int i)
        {
            return i;
        }
        if (b is float f)
        {
            return (long)f;
        }
        if (b is double d)
        {
            return (long)d;
        }
        if (b is decimal m)
        {
            return (long)m;
        }
        if (b is BigInteger bi)
        {
            return unchecked((long)(ulong)(bi & ulong.MaxValue));
        }
        throw new NotImplementedException(b.GetType().Name);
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
        if (b is decimal m)
        {
            return checked((int)m);
        }
        if (b is BigInteger bi)
        {
            return unchecked((int)(uint)(bi & uint.MaxValue));
        }
        throw new NotImplementedException();
    }


    public static implicit operator int(DummyNumber f) => f.IntValue();
    public static explicit operator float(DummyNumber f) => f.FloatValue();
    public static implicit operator DummyNumber(int f) => new DummyNumber(f);
    public static implicit operator DummyNumber(long f) => new DummyNumber(f);
    public static implicit operator DummyNumber(float f) => new DummyNumber(f);
    public static implicit operator DummyNumber(double f) => new DummyNumber(f);
    public static implicit operator DummyNumber(BigInteger b) => new DummyNumber(b);
    public static implicit operator DummyNumber(decimal m) => new DummyNumber(m);
   
    public int CompareTo(DummyNumber? other)
    {
        return ((IComparable)b).CompareTo(other.b);
    }

    public override bool Equals(object? obj)
    {
        return obj is DummyNumber other && b.Equals(other.b);
    }

    public Type GetUnderlyingType()
    {
        return b.GetType();
    }

    public override int GetHashCode()
    {
        return b.GetHashCode();
    }

    public override string ToString()
    {
        if (b is float f)
        {
            return f.ToString("f1", CultureInfo.InvariantCulture);
        }
        if (b is double d)
        {
            return d.ToString("f1", CultureInfo.InvariantCulture);
        }
        return b.ToString();
    }
}
