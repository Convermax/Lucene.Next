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

    public float FloatValue
    {
        get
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
    }

    public double DoubleValue
    {
        get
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
    }

    public long LongValue
    {
        get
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
                if (float.IsNaN(f)) return 0L;
                if (f >= long.MaxValue) return long.MaxValue;
                if (f <= long.MinValue) return long.MinValue;
                return (long)f;
            }
            if (b is double d)
            {
                if (double.IsNaN(d)) return 0L;
                if (d >= long.MaxValue) return long.MaxValue;
                if (d <= long.MinValue) return long.MinValue;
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
    }

    public int IntValue
    {
        get
        {
            if (b is int i)
            {
                return i;
            }
            if (b is long l)
            {
                return unchecked((int)l);
            }
            if (b is float f)
            {
                if (float.IsNaN(f)) return 0;
                if (f >= int.MaxValue) return int.MaxValue;
                if (f <= int.MinValue) return int.MinValue;
                return (int)f;
            }
            if (b is double d)
            {
                if (double.IsNaN(d)) return 0;
                if (d >= int.MaxValue) return int.MaxValue;
                if (d <= int.MinValue) return int.MinValue;
                return (int)d;
            }
            if (b is decimal m)
            {
                return (int)m;
            }
            if (b is BigInteger bi)
            {
                return unchecked((int)(uint)(bi & uint.MaxValue));
            }
            throw new NotImplementedException();
        }
    }

    public static implicit operator int(Number f) => f.IntValue;
    public static explicit operator float(Number f) => f.FloatValue;
    public static implicit operator Number(int f) => new Number(f);
    public static implicit operator Number(long f) => new Number(f);
    public static implicit operator Number(float f) => new Number(f);
    public static implicit operator Number(double f) => new Number(f);
    public static implicit operator Number(BigInteger b) => new Number(b);
    public static implicit operator Number(decimal m) => new Number(m);

    public int CompareTo(Number? other)
    {
        if (other is null)
            throw new NullReferenceException();
        if (b is double d1 && other.b is double d2)
            return DoubleUtils.Compare(d1, d2);
        if (b is float f1 && other.b is float f2)
            return FloatUtils.Compare(f1, f2);
        return ((IComparable)b).CompareTo(other.b);
    }

    public override bool Equals(object? obj)
    {
        if (obj is not Number other)
            return false;
        if (b is double d1 && other.b is double d2)
            return DoubleUtils.DoubleToInt64Bits(d1) == DoubleUtils.DoubleToInt64Bits(d2);
        if (b is float f1 && other.b is float f2)
            return FloatUtils.FloatToIntBits(f1) == FloatUtils.FloatToIntBits(f2);
        return b.Equals(other.b);
    }

    public Type UnderlyingType => b.GetType();

    public override int GetHashCode()
    {
        if (b is double d)
        {
            long bits = DoubleUtils.DoubleToInt64Bits(d);
            return (int)(bits ^ (bits >>> 32));
        }
        if (b is float f)
            return FloatUtils.FloatToIntBits(f);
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
