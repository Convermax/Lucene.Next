using System.Numerics;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;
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
            ? BigInteger.One / (mantissa * BigInteger.Pow(-exponent, 10))
            : (mantissa * BigInteger.Pow(exponent, 10));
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
            case float f:
                return new BigDecimal(f);
        }
        throw new NotImplementedException(b.Value.GetType().Name);
    }
}