using static Lucene.Tests.Util.TestUtil;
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

namespace Lucene.Tests.Util;
public class TestFloatingPointUlpEquality : LuceneTestCase
{
    public static void TestDoubleEqualsWithAllowedUlps()
    {
        AssertTrue(DoubleUlpEquals(0.0, -0.0, 1));
        AssertTrue(DoubleUlpEquals(double.MinValue, -0.0, 1));
        AssertFalse(DoubleUlpEquals(double.MinValue, -double.MinValue, 1));
        AssertTrue(DoubleUlpEquals(1.0, 1 + MathUtils.Ulp(1D), 1));
        AssertFalse(DoubleUlpEquals(1.0, 1 + 2 * MathUtils.Ulp(1D), 1));
        foreach (double value in new double[]
        {
            153.0,
            -128.0,
            0.0,
            1.0
        }

        )
        {
            AssertTrue(DoubleUlpEquals(value, value, 1));
            AssertTrue(DoubleUlpEquals(value, MathUtils.NextUp(value), 1));
            AssertFalse(DoubleUlpEquals(value, MathUtils.NextUp(MathUtils.NextUp(value)), 1));
            AssertTrue(DoubleUlpEquals(value, MathUtils.NextDown(value), 1));
            AssertFalse(DoubleUlpEquals(value, MathUtils.NextDown(MathUtils.NextDown(value)), 1));
            AssertFalse(DoubleUlpEquals(value, value, -1));
            AssertFalse(DoubleUlpEquals(value, MathUtils.NextUp(value), 0));
            AssertTrue(DoubleUlpEquals(value, MathUtils.NextUp(MathUtils.NextUp(value)), 2));
            AssertTrue(DoubleUlpEquals(value, MathUtils.NextDown(MathUtils.NextDown(value)), 2));
        }

        AssertTrue(DoubleUlpEquals(double.PositiveInfinity, double.PositiveInfinity, 1));
        AssertTrue(DoubleUlpEquals(double.MaxValue, double.PositiveInfinity, 1));
        AssertTrue(DoubleUlpEquals(double.NegativeInfinity, double.NegativeInfinity, 1));
        AssertTrue(DoubleUlpEquals(-double.MaxValue, double.NegativeInfinity, 1));
        AssertFalse(DoubleUlpEquals(double.NaN, double.NaN, 1));
        AssertFalse(DoubleUlpEquals(double.NaN, double.NaN, 0));
        AssertFalse(DoubleUlpEquals(double.NaN, 0, 0));
        AssertFalse(DoubleUlpEquals(0, double.NaN, 0));
        AssertFalse(DoubleUlpEquals(double.NaN, double.PositiveInfinity, 0));
        AssertFalse(DoubleUlpEquals(double.NaN, double.NegativeInfinity, 0));
        // Create a NaN representation 1 ulp above infinity.
        // This hits not equal coverage for binary representations within the ulp but using NaN.
        double nan = BitConverter.Int64BitsToDouble(BitConversion.DoubleToRawInt64Bits(double.PositiveInfinity) + 1);
        AssertFalse(DoubleUlpEquals(nan, double.PositiveInfinity, 1));
        AssertFalse(DoubleUlpEquals(double.PositiveInfinity, nan, 1));
        AssertFalse(DoubleUlpEquals(double.NegativeInfinity, double.PositiveInfinity, int.MaxValue));
        AssertFalse(DoubleUlpEquals(0, double.MaxValue, int.MaxValue));
        // Here: f == 5.304989477E-315;
        // it is used to test the maximum ULP distance between two opposite sign numbers.
        double f = BitConverter.Int64BitsToDouble(1L << 30);
        AssertFalse(DoubleUlpEquals(-f, f, int.MaxValue));
        AssertTrue(DoubleUlpEquals(-f, MathUtils.NextDown(f), int.MaxValue));
        AssertTrue(DoubleUlpEquals(MathUtils.NextUp(-f), f, int.MaxValue));
        // Maximum distance between same sign numbers.
        double f2 = BitConverter.Int64BitsToDouble((1L << 30) + int.MaxValue);
        AssertTrue(DoubleUlpEquals(f, f2, int.MaxValue));
        AssertFalse(DoubleUlpEquals(f, MathUtils.NextUp(f2), int.MaxValue));
        AssertFalse(DoubleUlpEquals(MathUtils.NextDown(f), f2, int.MaxValue));
    }

    public static void TestFloatEqualsWithAllowedUlps()
    {
        AssertTrue(FloatUlpEquals(0.0F, -0.0F, (short)(1)));
        AssertTrue(FloatUlpEquals(float.MinValue, -0.0F, (short)(1)));
        AssertFalse(FloatUlpEquals(float.MinValue, -float.MinValue, (short)(1)));
        AssertTrue(FloatUlpEquals(1.0F, 1F + MathUtils.Ulp(1F), (short)(1)));
        AssertFalse(FloatUlpEquals(1.0F, 1F + 2 * MathUtils.Ulp(1F), (short)(1)));
        foreach (float value in new float[]
        {
            153.0F,
            -128.0F,
            0.0F,
            1.0F
        }

        )
        {
            AssertTrue(FloatUlpEquals(value, value, (short)(1)));
            AssertTrue(FloatUlpEquals(value, MathUtils.NextUp(value), (short)(1)));
            AssertFalse(FloatUlpEquals(value, MathUtils.NextUp(MathUtils.NextUp(value)), (short)(1)));
            AssertTrue(FloatUlpEquals(value, MathUtils.NextDown(value), (short)(1)));
            AssertFalse(FloatUlpEquals(value, MathUtils.NextDown(MathUtils.NextDown(value)), (short)(1)));
            AssertFalse(FloatUlpEquals(value, value, (short)(-1)));
            AssertFalse(FloatUlpEquals(value, MathUtils.NextUp(value), (short)(0)));
            AssertTrue(FloatUlpEquals(value, MathUtils.NextUp(MathUtils.NextUp(value)), (short)(2)));
            AssertTrue(FloatUlpEquals(value, MathUtils.NextDown(MathUtils.NextDown(value)), (short)(2)));
        }

        AssertTrue(FloatUlpEquals(float.PositiveInfinity, float.PositiveInfinity, (short)(1)));
        AssertTrue(FloatUlpEquals(float.MaxValue, float.PositiveInfinity, (short)(1)));
        AssertTrue(FloatUlpEquals(float.NegativeInfinity, float.NegativeInfinity, (short)(1)));
        AssertTrue(FloatUlpEquals(-float.MaxValue, float.NegativeInfinity, (short)(1)));
        AssertFalse(FloatUlpEquals(float.NaN, float.NaN, (short)(1)));
        AssertFalse(FloatUlpEquals(float.NaN, float.NaN, (short)(0)));
        AssertFalse(FloatUlpEquals(float.NaN, 0, (short)(0)));
        AssertFalse(FloatUlpEquals(0, float.NaN, (short)(0)));
        AssertFalse(FloatUlpEquals(float.NaN, float.PositiveInfinity, (short)(0)));
        AssertFalse(FloatUlpEquals(float.NaN, float.NegativeInfinity, (short)(0)));
        AssertFalse(FloatUlpEquals(float.NegativeInfinity, float.PositiveInfinity, (short)(32767)));
        // The 31-bit integer specification of the max positive ULP allows an extremely
        // large range of a 23-bit mantissa and 8-bit exponent
        AssertTrue(FloatUlpEquals(0, float.MaxValue, (short)(32767)));
        // Here: f == 2;
        // it is used to test the maximum ULP distance between two opposite sign numbers.
        float f = FloatUtils.IntBitsToFloat(1 << 30);
        AssertFalse(FloatUlpEquals(-f, f, (short)(32767)));
        AssertTrue(FloatUlpEquals(-f, MathUtils.NextDown(f), (short)(32767)));
        AssertTrue(FloatUlpEquals(MathUtils.NextUp(-f), f, (short)(32767)));
        // Maximum distance between same sign finite numbers is not possible as the upper
        // limit is NaN. Check that it is not equal to anything.
        float f2 = FloatUtils.IntBitsToFloat(int.MaxValue);
        AssertEquals(double.NaN, f2, 0);
        AssertFalse(FloatUlpEquals(f2, float.MaxValue, (short)(32767)));
        AssertFalse(FloatUlpEquals(f2, 0, (short)(32767)));
    }
}