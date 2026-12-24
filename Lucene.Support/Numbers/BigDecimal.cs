using System.Numerics;

namespace Lucene.Support;

public class BigDecimal
{
    private int exponent;
    private BigInteger mantissa;

    public BigDecimal(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            throw new FormatException("Infinite or NaN");
        long bits = BitConverter.DoubleToInt64Bits(value);
        int sign = (bits >> 63) == 0 ? 1 : -1;
        int exp = (int)((bits >> 52) & 0x7FFL);
        long sig = exp == 0 ? (bits & 0xFFFFFFFFFFFFFL) << 1 : (bits & 0xFFFFFFFFFFFFFL) | (1L << 52);
        exp -= 1075;
        if (sig == 0)
        {
            this.mantissa = BigInteger.Zero;
            this.exponent = 0;
            return;
        }
        while ((sig & 1L) == 0)
        {
            sig >>= 1;
            exp++;
        }
        BigInteger m = sign * new BigInteger(sig);
        if (exp >= 0)
        {
            this.mantissa = m << exp;
            this.exponent = 0;
        }
        else
        {
            this.mantissa = m * BigInteger.Pow(5, -exp);
            this.exponent = exp;
        }
    }

    public BigDecimal(decimal value)
    {
        int[] bits = decimal.GetBits(value);
        bool negative = (bits[3] & unchecked((int)0x80000000)) != 0;
        int scale = (bits[3] >> 16) & 0x7F;
        BigInteger unscaled = (new BigInteger((uint)bits[2]) << 64)
            | (new BigInteger((uint)bits[1]) << 32)
            | (uint)bits[0];
        this.mantissa = negative ? -unscaled : unscaled;
        this.exponent = -scale;
    }

    public BigDecimal(BigInteger mantissa)
    {
        this.mantissa = mantissa;
        this.exponent = 0;
    }

    public BigDecimal(BigInteger mantissa, int exponent)
    {
        this.mantissa = mantissa;
        this.exponent = exponent;
    }

    public BigInteger ToBigIntegerExact()
    {
        if (exponent == 0)
            return mantissa;
        if (exponent > 0)
            return mantissa * BigInteger.Pow(10, exponent);
        BigInteger q = BigInteger.DivRem(mantissa, BigInteger.Pow(10, -exponent), out BigInteger rem);
        if (!rem.IsZero)
            throw new ArithmeticException("Rounding necessary");
        return q;
    }

    public BigInteger ToBigInteger()
    {
        return exponent < 0
            ? mantissa / BigInteger.Pow(10, -exponent)
            : mantissa * BigInteger.Pow(10, exponent);
    }

    public static BigDecimal operator *(BigDecimal left, BigDecimal right)
    {
        return new BigDecimal(left.mantissa * right.mantissa, left.exponent + right.exponent);
    }

    public static explicit operator BigDecimal(Number b)
    {
        switch (b.Value)
        {
            case int i:
                return new BigDecimal(i, 0);
            case long l:
                return new BigDecimal(l, 0);
            case BigInteger bi:
                return new BigDecimal(bi);
            case decimal m:
                return new BigDecimal(m);
            case float f:
                return new BigDecimal(f);
            case double d:
                return new BigDecimal(d);
        }
        throw new NotImplementedException(b.Value.GetType().Name);
    }
}
