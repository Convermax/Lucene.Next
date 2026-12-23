using System.Numerics;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace J2N;
public class BigDecimal
{
    private int exponent;
    private BigInteger mantissa;
    private int v;

    public BigDecimal(double value)
    {
        var mantissa = (BigInteger)value;
        var exponent = 0;
        double scaleFactor = 1;
        while (Math.Abs(value * scaleFactor - (double)mantissa) > 0)
        {
            exponent -= 1;
            scaleFactor *= 10;
            mantissa = (BigInteger)(value * scaleFactor);
        }
        this.mantissa = mantissa;
        this.exponent = exponent;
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

        throw new NotImplementedException();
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
    public static explicit operator BigDecimal(DummyNumber b) {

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