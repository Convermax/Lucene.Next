using static Org.Apache.Lucene.Tests.Util.TestUtil;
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

namespace Org.Apache.Lucene.Tests.Util;
public class TestFloatingPointUlpEquality : LuceneTestCase
{
    public static void TestDoubleEqualsWithAllowedUlps()
    {
        AssertTrue(DoubleUlpEquals(0.0, -0.0, 1));
        AssertTrue(DoubleUlpEquals(double.MinValue, -0.0, 1));
        AssertFalse(DoubleUlpEquals(double.MinValue, -double.MinValue, 1));
        AssertTrue(DoubleUlpEquals(1.0, 1 + Math.Ulp(1D), 1));
        AssertFalse(DoubleUlpEquals(1.0, 1 + 2 * Math.Ulp(1D), 1));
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
            AssertTrue(DoubleUlpEquals(value, Math.NextUp(value), 1));
            AssertFalse(DoubleUlpEquals(value, Math.NextUp(Math.NextUp(value)), 1));
            AssertTrue(DoubleUlpEquals(value, Math.NextDown(value), 1));
            AssertFalse(DoubleUlpEquals(value, Math.NextDown(Math.NextDown(value)), 1));
            AssertFalse(DoubleUlpEquals(value, value, -1));
            AssertFalse(DoubleUlpEquals(value, Math.NextUp(value), 0));
            AssertTrue(DoubleUlpEquals(value, Math.NextUp(Math.NextUp(value)), 2));
            AssertTrue(DoubleUlpEquals(value, Math.NextDown(Math.NextDown(value)), 2));
        }

        AssertTrue(DoubleUlpEquals(Double.POSITIVE_INFINITY, Double.POSITIVE_INFINITY, 1));
        AssertTrue(DoubleUlpEquals(Double.MaxValue, Double.POSITIVE_INFINITY, 1));
        AssertTrue(DoubleUlpEquals(Double.NEGATIVE_INFINITY, Double.NEGATIVE_INFINITY, 1));
        AssertTrue(DoubleUlpEquals(-Double.MaxValue, Double.NEGATIVE_INFINITY, 1));
        AssertFalse(DoubleUlpEquals(Double.NaN, Double.NaN, 1));
        AssertFalse(DoubleUlpEquals(Double.NaN, Double.NaN, 0));
        AssertFalse(DoubleUlpEquals(Double.NaN, 0, 0));
        AssertFalse(DoubleUlpEquals(0, Double.NaN, 0));
        AssertFalse(DoubleUlpEquals(Double.NaN, Double.POSITIVE_INFINITY, 0));
        AssertFalse(DoubleUlpEquals(Double.NaN, Double.NEGATIVE_INFINITY, 0));
        // Create a NaN representation 1 ulp above infinity.
        // This hits not equal coverage for binary representations within the ulp but using NaN.
        double nan = BitConverter.Int64BitsToDouble(BitConverter.DoubleToRawInt64Bits(Double.POSITIVE_INFINITY) + 1);
        AssertFalse(DoubleUlpEquals(nan, Double.POSITIVE_INFINITY, 1));
        AssertFalse(DoubleUlpEquals(Double.POSITIVE_INFINITY, nan, 1));
        AssertFalse(DoubleUlpEquals(Double.NEGATIVE_INFINITY, Double.POSITIVE_INFINITY, int.MaxValue));
        AssertFalse(DoubleUlpEquals(0, Double.MaxValue, int.MaxValue));
        // Here: f == 5.304989477E-315;
        // it is used to test the maximum ULP distance between two opposite sign numbers.
        double f = BitConverter.Int64BitsToDouble(1L << 30);
        AssertFalse(DoubleUlpEquals(-f, f, int.MaxValue));
        AssertTrue(DoubleUlpEquals(-f, Math.NextDown(f), int.MaxValue));
        AssertTrue(DoubleUlpEquals(Math.NextUp(-f), f, int.MaxValue));
        // Maximum distance between same sign numbers.
        double f2 = BitConverter.Int64BitsToDouble((1L << 30) + int.MaxValue);
        AssertTrue(DoubleUlpEquals(f, f2, int.MaxValue));
        AssertFalse(DoubleUlpEquals(f, Math.NextUp(f2), int.MaxValue));
        AssertFalse(DoubleUlpEquals(Math.NextDown(f), f2, int.MaxValue));
    }

    public static void TestFloatEqualsWithAllowedUlps()
    {
        AssertTrue(FloatUlpEquals(0.0F, -0.0F, (short)(1)));
        AssertTrue(FloatUlpEquals(float.MinValue, -0.0F, (short)(1)));
        AssertFalse(FloatUlpEquals(float.MinValue, -float.MinValue, (short)(1)));
        AssertTrue(FloatUlpEquals(1.0F, 1F + Math.Ulp(1F), (short)(1)));
        AssertFalse(FloatUlpEquals(1.0F, 1F + 2 * Math.Ulp(1F), (short)(1)));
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
            AssertTrue(FloatUlpEquals(value, Math.NextUp(value), (short)(1)));
            AssertFalse(FloatUlpEquals(value, Math.NextUp(Math.NextUp(value)), (short)(1)));
            AssertTrue(FloatUlpEquals(value, Math.NextDown(value), (short)(1)));
            AssertFalse(FloatUlpEquals(value, Math.NextDown(Math.NextDown(value)), (short)(1)));
            AssertFalse(FloatUlpEquals(value, value, (short)(-1)));
            AssertFalse(FloatUlpEquals(value, Math.NextUp(value), (short)(0)));
            AssertTrue(FloatUlpEquals(value, Math.NextUp(Math.NextUp(value)), (short)(2)));
            AssertTrue(FloatUlpEquals(value, Math.NextDown(Math.NextDown(value)), (short)(2)));
        }

        AssertTrue(FloatUlpEquals(Float.POSITIVE_INFINITY, Float.POSITIVE_INFINITY, (short)(1)));
        AssertTrue(FloatUlpEquals(float.MaxValue, Float.POSITIVE_INFINITY, (short)(1)));
        AssertTrue(FloatUlpEquals(Float.NEGATIVE_INFINITY, Float.NEGATIVE_INFINITY, (short)(1)));
        AssertTrue(FloatUlpEquals(-float.MaxValue, Float.NEGATIVE_INFINITY, (short)(1)));
        AssertFalse(FloatUlpEquals(Float.NaN, Float.NaN, (short)(1)));
        AssertFalse(FloatUlpEquals(Float.NaN, Float.NaN, (short)(0)));
        AssertFalse(FloatUlpEquals(Float.NaN, 0, (short)(0)));
        AssertFalse(FloatUlpEquals(0, Float.NaN, (short)(0)));
        AssertFalse(FloatUlpEquals(Float.NaN, Float.POSITIVE_INFINITY, (short)(0)));
        AssertFalse(FloatUlpEquals(Float.NaN, Float.NEGATIVE_INFINITY, (short)(0)));
        AssertFalse(FloatUlpEquals(Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY, (short)(32767)));
        // The 31-bit integer specification of the max positive ULP allows an extremely
        // large range of a 23-bit mantissa and 8-bit exponent
        AssertTrue(FloatUlpEquals(0, float.MaxValue, (short)(32767)));
        // Here: f == 2;
        // it is used to test the maximum ULP distance between two opposite sign numbers.
        float f = Float.IntBitsToFloat(1 << 30);
        AssertFalse(FloatUlpEquals(-f, f, (short)(32767)));
        AssertTrue(FloatUlpEquals(-f, Math.NextDown(f), (short)(32767)));
        AssertTrue(FloatUlpEquals(Math.NextUp(-f), f, (short)(32767)));
        // Maximum distance between same sign finite numbers is not possible as the upper
        // limit is NaN. Check that it is not equal to anything.
        float f2 = Float.IntBitsToFloat(int.MaxValue);
        AssertEquals(Double.NaN, f2, 0);
        AssertFalse(FloatUlpEquals(f2, float.MaxValue, (short)(32767)));
        AssertFalse(FloatUlpEquals(f2, 0, (short)(32767)));
    }
}