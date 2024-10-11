using System.Numerics;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace System;
public class BigDecimal
{
    public BigInteger ToBigIntegerExact()
    {
        throw new NotImplementedException();
    }
    public static explicit operator BigDecimal(DummyNumber b) => throw new NotImplementedException();
}