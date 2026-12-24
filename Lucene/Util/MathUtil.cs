namespace Lucene.Util;

/// <summary>
/// Math static utility methods.
/// </summary>
public sealed class MathUtil
{
    // No instance:
    private MathUtil()
    {
    }

    /// <summary>
    /// Returns <c>x &lt;= 0 ? 0 : Math.floor(Math.log(x) / Math.log(base))</c>
    /// </summary>
    /// <param name="base">must be <c>&gt; 1</c></param>
    public static int Log(long x, int @base)
    {
        if (@base == 2)
        {
            // This specialized method is 30x faster.
            return x <= 0 ? 0 : 63 - LongUtils.NumberOfLeadingZeros(x);
        }
        else if (@base <= 1)
        {
            throw new ArgumentException("base must be > 1");
        }

        int ret = 0;
        while (x >= @base)
        {
            x /= @base;
            ret++;
        }

        return ret;
    }

    /// <summary>
    /// Calculates logarithm in a given base with doubles.
    /// </summary>
    public static double Log(double @base, double x)
    {
        return Math.Log(x) / Math.Log(@base);
    }

    // see
    // http://en.wikipedia.org/wiki/Binary_GCD_algorithm#Iterative_version_in_C.2B.2B_using_ctz_.28count_trailing_zeros.29
    /// <summary>
    /// <para>
    /// Return the greatest common divisor of <c>a</c> and <c>b</c>, consistently with
    /// <c>BigInteger.Gcd(BigInteger)</c>.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: A greatest common divisor must be positive, but <c>2^64</c> cannot be
    /// expressed as a long although it is the GCD of <c>long.MIN_VALUE</c> and <c>0</c> and the
    /// GCD of <c>long.MIN_VALUE</c> and <c>long.MIN_VALUE</c>. So in these 2 cases, and only them,
    /// this method will return <c>long.MIN_VALUE</c>.
    /// </para>
    /// </summary>
    public static long Gcd(long a, long b)
    {
        a = MathUtils.Abs(a);
        b = MathUtils.Abs(b);
        if (a == 0)
        {
            return b;
        }
        else if (b == 0)
        {
            return a;
        }

        int commonTrailingZeros = LongUtils.NumberOfTrailingZeros(a | b);
        a >>>= LongUtils.NumberOfTrailingZeros(a);
        while (true)
        {
            b >>>= LongUtils.NumberOfTrailingZeros(b);
            if (a == b)
            {
                break;
            }
            else if (a > b || a == long.MinValue)
            {
                // MIN_VALUE is treated as 2^64
                long tmp = a;
                a = b;
                b = tmp;
            }

            if (a == 1)
            {
                break;
            }

            b -= a;
        }

        return a << commonTrailingZeros;
    }

    /// <summary>
    /// <para>
    /// Calculates inverse hyperbolic sine of a <c>double</c> value.
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is NaN, then the result is NaN.</description></item>
    /// <item><description>If the argument is zero, then the result is a zero with the same sign as the argument.</description></item>
    /// <item><description>If the argument is infinite, then the result is infinity with the same sign as the
    ///       argument.</description></item>
    /// </list>
    /// </summary>
    public static double Asinh(double a)
    {
        double sign;
        // check the sign bit of the raw representation to handle -0
        if (DoubleUtils.DoubleToRawInt64Bits(a) < 0)
        {
            a = Math.Abs(a);
            sign = -1.0D;
        }
        else
        {
            sign = 1.0D;
        }

        return sign * Math.Log(Math.Sqrt(a * a + 1.0D) + a);
    }

    /// <summary>
    /// <para>
    /// Calculates inverse hyperbolic cosine of a <c>double</c> value.
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is NaN, then the result is NaN.</description></item>
    /// <item><description>If the argument is +1, then the result is a zero.</description></item>
    /// <item><description>If the argument is positive infinity, then the result is positive infinity.</description></item>
    /// <item><description>If the argument is less than 1, then the result is NaN.</description></item>
    /// </list>
    /// </summary>
    public static double Acosh(double a)
    {
        return Math.Log(Math.Sqrt(a * a - 1.0D) + a);
    }

    /// <summary>
    /// <para>
    /// Calculates inverse hyperbolic tangent of a <c>double</c> value.
    /// </para>
    /// <para>
    /// Special cases:
    /// </para>
    /// <list type="bullet">
    /// <item><description>If the argument is NaN, then the result is NaN.</description></item>
    /// <item><description>If the argument is zero, then the result is a zero with the same sign as the argument.</description></item>
    /// <item><description>If the argument is +1, then the result is positive infinity.</description></item>
    /// <item><description>If the argument is -1, then the result is negative infinity.</description></item>
    /// <item><description>If the argument's absolute value is greater than 1, then the result is NaN.</description></item>
    /// </list>
    /// </summary>
    public static double Atanh(double a)
    {
        double mult;
        // check the sign bit of the raw representation to handle -0
        if (DoubleUtils.DoubleToRawInt64Bits(a) < 0)
        {
            a = Math.Abs(a);
            mult = -0.5D;
        }
        else
        {
            mult = 0.5D;
        }

        return mult * Math.Log((1.0D + a) / (1.0D - a));
    }

    /// <summary>
    /// Return a relative error bound for a sum of <c>numValues</c> positive doubles, computed using
    /// recursive summation, ie. sum = x1 + ... + xn. NOTE: This only works if all values are POSITIVE
    /// so that Σ |xi| == |Σ xi|. This uses formula 3.5 from Higham, Nicholas J. (1993), "The accuracy
    /// of floating point summation", SIAM Journal on Scientific Computing.
    /// </summary>
    public static double SumRelativeErrorBound(int numValues)
    {
        if (numValues <= 1)
        {
            return 0;
        }

        // u = unit roundoff in the paper, also called machine precision or machine epsilon
        double u = Math.ScaleB(1.0, -52);
        return (numValues - 1) * u;
    }

    /// <summary>
    /// Return the maximum possible sum across <c>numValues</c> non-negative doubles, assuming one sum
    /// yielded <c>sum</c>.
    /// </summary>
    /// <seealso cref="SumRelativeErrorBound(int)"/>
    public static double SumUpperBound(double sum, int numValues)
    {
        if (numValues <= 2)
        {
            // When there are only two clauses, the sum is always the same regardless
            // of the order.
            return sum;
        }

        // The error of sums depends on the order in which values are summed up. In
        // order to avoid this issue, we compute an upper bound of the value that
        // the sum may take. If the max relative error is b, then it means that two
        // sums are always within 2*b of each other.
        // For conjunctions, we could skip this error factor since the order in which
        // scores are summed up is predictable, but in practice, this wouldn't help
        // much since the delta that is introduced by this error factor is usually
        // cancelled by the float cast.
        double b = MathUtil.SumRelativeErrorBound(numValues);
        return (1.0 + 2 * b) * sum;
    }

    /// <summary>
    /// Return the min of the two given unsigned integers.
    /// </summary>
    public static int UnsignedMin(int a, int b)
    {
        return Integer.CompareUnsigned(a, b) < 0 ? a : b;
    }
}
