using Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Util;
public class TestMathUtil : LuceneTestCase
{
    private static readonly long[] PRIMES = new long[]
    {
        2,
        3,
        5,
        7,
        11,
        13,
        17,
        19,
        23,
        29
    };
    internal static long RandomLong()
    {
        if (Random().NextBoolean())
        {
            long l = 1;
            if (Random().NextBoolean())
            {
                l *= -1;
            }

            foreach (long i in PRIMES)
            {
                int m = Random().NextInt(3);
                for (int j = 0; j < m; ++j)
                {
                    l *= i;
                }
            }

            return l;
        }
        else if (Random().NextBoolean())
        {
            return Random().NextLong();
        }
        else
        {
            return RandomPicks.RandomFrom(Random(), DummyArrays.AsList(long.MinValue, long.MaxValue, 0L, -1L, 1L));
        }
    }

    // slow version used for testing
    internal static long Gcd(long l1, long l2)
    {
        BigInteger gcd = new BigInteger(l1).Gcd(new BigInteger(l2));
        if (Asserts.Enabled && !(gcd.BitCount() <= 64))
            throw new InvalidOperationException("gcd.BitCount()<=64");
        return gcd.LongValue();
    }

    public virtual void TestGCD()
    {
        int iters = AtLeast(100);
        for (int i = 0; i < iters; ++i)
        {
            long l1 = RandomLong();
            long l2 = RandomLong();
            long gcd = MathUtil.Gcd(l1, l2);
            long actualGcd = Gcd(l1, l2);
            AssertEquals(actualGcd, gcd);
            if (gcd != 0)
            {
                AssertEquals(l1, (l1 / gcd) * gcd);
                AssertEquals(l2, (l2 / gcd) * gcd);
            }
        }
    }

    // ported test from commons-math
    public virtual void TestGCD2()
    {
        long a = 30;
        long b = 50;
        long c = 77;
        AssertEquals(0, MathUtil.Gcd(0, 0));
        AssertEquals(b, MathUtil.Gcd(0, b));
        AssertEquals(a, MathUtil.Gcd(a, 0));
        AssertEquals(b, MathUtil.Gcd(0, -b));
        AssertEquals(a, MathUtil.Gcd(-a, 0));
        AssertEquals(10, MathUtil.Gcd(a, b));
        AssertEquals(10, MathUtil.Gcd(-a, b));
        AssertEquals(10, MathUtil.Gcd(a, -b));
        AssertEquals(10, MathUtil.Gcd(-a, -b));
        AssertEquals(1, MathUtil.Gcd(a, c));
        AssertEquals(1, MathUtil.Gcd(-a, c));
        AssertEquals(1, MathUtil.Gcd(a, -c));
        AssertEquals(1, MathUtil.Gcd(-a, -c));
        AssertEquals(3L * (1L << 45), MathUtil.Gcd(3L * (1L << 50), 9L * (1L << 45)));
        AssertEquals(1L << 45, MathUtil.Gcd(1L << 45, long.MinValue));
        AssertEquals(long.MaxValue, MathUtil.Gcd(long.MaxValue, 0L));
        AssertEquals(long.MaxValue, MathUtil.Gcd(-long.MaxValue, 0L));
        AssertEquals(1, MathUtil.Gcd(60247241209L, 153092023L));
        AssertEquals(long.MinValue, MathUtil.Gcd(long.MinValue, 0));
        AssertEquals(long.MinValue, MathUtil.Gcd(0, long.MinValue));
        AssertEquals(long.MinValue, MathUtil.Gcd(long.MinValue, long.MinValue));
    }

    public virtual void TestAcoshMethod()
    {
        // acosh(NaN) == NaN
        AssertTrue(double.IsNaN(MathUtil.Acosh(double.NaN)));
        // acosh(1) == +0
        AssertEquals(0, DoubleUtils.DoubleToInt64Bits(MathUtil.Acosh(1D)));
        // acosh(POSITIVE_INFINITY) == POSITIVE_INFINITY
        AssertEquals(DoubleUtils.DoubleToInt64Bits(double.PositiveInfinity), DoubleUtils.DoubleToInt64Bits(MathUtil.Acosh(double.PositiveInfinity)));
        // acosh(x) : x < 1 == NaN
        // x < 1
        AssertTrue(double.IsNaN(MathUtil.Acosh(0.9D)));
        // x == 0
        AssertTrue(double.IsNaN(MathUtil.Acosh(0D)));
        // x == -0
        AssertTrue(double.IsNaN(MathUtil.Acosh(-0D)));
        // x < 0
        AssertTrue(double.IsNaN(MathUtil.Acosh(-0.9D)));
        // x == -1
        AssertTrue(double.IsNaN(MathUtil.Acosh(-1D)));
        // x < -1
        AssertTrue(double.IsNaN(MathUtil.Acosh(-10D)));
        // x == -Inf
        AssertTrue(double.IsNaN(MathUtil.Acosh(double.NegativeInfinity)));
        double epsilon = 0.000001;
        AssertEquals(0, MathUtil.Acosh(1), epsilon);
        AssertEquals(1.5667992369724109, MathUtil.Acosh(2.5), epsilon);
        AssertEquals(14.719378760739708, MathUtil.Acosh(1234567.89), epsilon);
    }

    public virtual void TestAsinhMethod()
    {
        // asinh(NaN) == NaN
        AssertTrue(double.IsNaN(MathUtil.Asinh(double.NaN)));
        // asinh(+0) == +0
        AssertEquals(0, DoubleUtils.DoubleToInt64Bits(MathUtil.Asinh(0D)));
        // asinh(-0) == -0
        AssertEquals(DoubleUtils.DoubleToInt64Bits(-0D), DoubleUtils.DoubleToInt64Bits(MathUtil.Asinh(-0D)));
        // asinh(POSITIVE_INFINITY) == POSITIVE_INFINITY
        AssertEquals(DoubleUtils.DoubleToInt64Bits(double.PositiveInfinity), DoubleUtils.DoubleToInt64Bits(MathUtil.Asinh(double.PositiveInfinity)));
        // asinh(NEGATIVE_INFINITY) == NEGATIVE_INFINITY
        AssertEquals(BitConverter.DoubleToInt64Bits(double.NegativeInfinity), BitConverter.DoubleToInt64Bits(MathUtil.Asinh(double.NegativeInfinity)));
        double epsilon = 0.000001;
        AssertEquals(-14.719378760740035, MathUtil.Asinh(-1234567.89), epsilon);
        AssertEquals(-1.6472311463710958, MathUtil.Asinh(-2.5), epsilon);
        AssertEquals(-0.8813735870195429, MathUtil.Asinh(-1), epsilon);
        AssertEquals(0, MathUtil.Asinh(0), 0);
        AssertEquals(0.8813735870195429, MathUtil.Asinh(1), epsilon);
        AssertEquals(1.6472311463710958, MathUtil.Asinh(2.5), epsilon);
        AssertEquals(14.719378760740035, MathUtil.Asinh(1234567.89), epsilon);
    }

    public virtual void TestAtanhMethod()
    {
        // atanh(NaN) == NaN
        AssertTrue(double.IsNaN(MathUtil.Atanh(double.NaN)));
        // atanh(+0) == +0
        AssertEquals(0, DoubleUtils.DoubleToInt64Bits(MathUtil.Atanh(0D)));
        // atanh(-0) == -0
        AssertEquals(DoubleUtils.DoubleToInt64Bits(-0D), DoubleUtils.DoubleToInt64Bits(MathUtil.Atanh(-0D)));
        // atanh(1) == POSITIVE_INFINITY
        AssertEquals(DoubleUtils.DoubleToInt64Bits(double.PositiveInfinity), DoubleUtils.DoubleToInt64Bits(MathUtil.Atanh(1D)));
        // atanh(-1) == NEGATIVE_INFINITY
        AssertEquals(DoubleUtils.DoubleToInt64Bits(double.NegativeInfinity), DoubleUtils.DoubleToInt64Bits(MathUtil.Atanh(-1D)));
        // atanh(x) : Math.abs(x) > 1 == NaN
        // x > 1
        AssertTrue(double.IsNaN(MathUtil.Atanh(1.1D)));
        // x == Inf
        AssertTrue(double.IsNaN(MathUtil.Atanh(double.PositiveInfinity)));
        // x < -1
        AssertTrue(double.IsNaN(MathUtil.Atanh(-1.1D)));
        // x == -Inf
        AssertTrue(double.IsNaN(MathUtil.Atanh(double.NegativeInfinity)));
        double epsilon = 0.000001;
        AssertEquals(double.NegativeInfinity, MathUtil.Atanh(-1), 0);
        AssertEquals(-0.5493061443340549, MathUtil.Atanh(-0.5), epsilon);
        AssertEquals(0, MathUtil.Atanh(0), 0);
        AssertEquals(0.5493061443340549, MathUtil.Atanh(0.5), epsilon);
        AssertEquals(double.PositiveInfinity, MathUtil.Atanh(1), 0);
    }

    public virtual void TestUnsignedMin()
    {
        AssertEquals(0, MathUtil.UnsignedMin(0, 0));
        AssertEquals(0, MathUtil.UnsignedMin(0, 3));
        AssertEquals(0, MathUtil.UnsignedMin(3, 0));
        AssertEquals(0, MathUtil.UnsignedMin(0, int.MaxValue));
        AssertEquals(0, MathUtil.UnsignedMin(int.MaxValue, 0));
        AssertEquals(int.MaxValue, MathUtil.UnsignedMin(int.MaxValue, unchecked(int.MaxValue + 1)));
        AssertEquals(int.MaxValue, MathUtil.UnsignedMin(unchecked(int.MaxValue + 1), int.MaxValue));
        AssertEquals(int.MaxValue, MathUtil.UnsignedMin(int.MaxValue, int.MinValue));
        AssertEquals(int.MaxValue, MathUtil.UnsignedMin(int.MinValue, int.MaxValue));
        AssertEquals(int.MinValue, MathUtil.UnsignedMin(int.MinValue, -1));
        AssertEquals(int.MinValue, MathUtil.UnsignedMin(-1, int.MinValue));
        AssertEquals(int.MinValue, MathUtil.UnsignedMin(int.MinValue, int.MinValue));
    }
}