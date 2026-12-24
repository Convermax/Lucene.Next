using System.Numerics;

namespace Lucene.Support;

public class Number : IComparable<Number>
{
    private readonly object b;
    internal object Value => b;
    private Number(object b)
    {
        this.b = b;
    }

    public float FloatValue()
    {
        if (b is float f)
        {
            return f;
        }
        if (b is long l)
        {
            return l;
        }
        if (b is double d)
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
        if (b is int i)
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

    public static implicit operator int(Number f) => f.IntValue();
    public static explicit operator float(Number f) => f.FloatValue();
    public static implicit operator Number(int f) => new Number(f);
    public static implicit operator Number(long f) => new Number(f);
    public static implicit operator Number(float f) => new Number(f);
    public static implicit operator Number(double f) => new Number(f);
    public static implicit operator Number(BigInteger b) => new Number(b);
    public static implicit operator Number(decimal m) => new Number(m);

    public int CompareTo(Number? other)
    {
        return ((IComparable)b).CompareTo(other.b);
    }

    public override bool Equals(object? obj)
    {
        return obj is Number other && b.Equals(other.b);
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
            return JavaText.Format(f);
        }
        if (b is double d)
        {
            return JavaText.Format(d);
        }
        return b.ToString();
    }
}
