using System.Numerics;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;
public class BigDecimal
{
    public BigDecimal(double v)
    {
    }

    public BigDecimal(BigInteger range)
    {
    }

    public BigInteger ToBigIntegerExact()
    {
        throw new NotImplementedException();
    }
    public BigInteger ToBigInteger()
    {
        throw new NotImplementedException();
    }
    public static BigDecimal operator *(BigDecimal left, BigDecimal right)
    {
        throw new NotImplementedException();
    }
    public static explicit operator BigDecimal(DummyNumber b) => throw new NotImplementedException();
}