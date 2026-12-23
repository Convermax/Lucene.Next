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
public class TestNumericUtils : LuceneTestCase
{
    /// <summary>
    /// generate a series of encoded longs, each numerical one bigger than the one before. check for
    /// correct ordering of the encoded bytes and that values round-trip.
    /// </summary>
    public virtual void TestLongConversionAndOrdering()
    {
        BytesRef previous = null;
        BytesRef current = new BytesRef(new byte[sizeof(long) ]);
        for (long value = -100000L; value < 100000L; value++)
        {
            NumericUtils.LongToSortableBytes(value, current.bytes, current.offset);
            if (previous == null)
            {
                previous = new BytesRef(new byte[sizeof(long) ]);
            }
            else
            {
                // test if smaller
                AssertTrue("current bigger than previous: ", previous.CompareTo(current) < 0);
            }

            // test is back and forward conversion works
            AssertEquals("forward and back conversion should generate same long", value, NumericUtils.SortableBytesToLong(current.bytes, current.offset));
            // next step
            Array.Copy(current.bytes, current.offset, previous.bytes, previous.offset, current.length);
        }
    }

    /// <summary>
    /// generate a series of encoded ints, each numerical one bigger than the one before. check for
    /// correct ordering of the encoded bytes and that values round-trip.
    /// </summary>
    public virtual void TestIntConversionAndOrdering()
    {
        BytesRef previous = null;
        BytesRef current = new BytesRef(new byte[sizeof(int)]);
        for (int value = -100000; value < 100000; value++)
        {
            NumericUtils.IntToSortableBytes(value, current.bytes, current.offset);
            if (previous == null)
            {
                previous = new BytesRef(new byte[sizeof(int)]);
            }
            else
            {
                // test if smaller
                AssertTrue("current bigger than previous: ", previous.CompareTo(current) < 0);
            }

            // test is back and forward conversion works
            AssertEquals("forward and back conversion should generate same int", value, NumericUtils.SortableBytesToInt(current.bytes, current.offset));
            // next step
            Array.Copy(current.bytes, current.offset, previous.bytes, previous.offset, current.length);
        }
    }

    /// <summary>
    /// generate a series of encoded BigIntegers, each numerical one bigger than the one before. check
    /// for correct ordering of the encoded bytes and that values round-trip.
    /// </summary>
    public virtual void TestBigIntConversionAndOrdering()
    {
        // we need at least 3 bytes of storage.
        int size = TestUtil.NextInt(Random(), 3, 16);
        BytesRef previous = null;
        BytesRef current = new BytesRef(new byte[size]);
        for (long value = -100000L; value < 100000L; value++)
        {
            NumericUtils.BigIntToSortableBytes(new BigInteger(value), size, current.bytes, current.offset);
            if (previous == null)
            {
                previous = new BytesRef(new byte[size]);
            }
            else
            {
                // test if smaller
                AssertTrue("current bigger than previous: ", previous.CompareTo(current) < 0);
            }

            // test is back and forward conversion works
            AssertEquals("forward and back conversion should generate same BigInteger", new BigInteger(value), NumericUtils.SortableBytesToBigInt(current.bytes, current.offset, current.length));
            // next step
            Array.Copy(current.bytes, current.offset, previous.bytes, previous.offset, current.length);
        }
    }

    /// <summary>
    /// check extreme values of longs check for correct ordering of the encoded bytes and that values
    /// round-trip.
    /// </summary>
    public virtual void TestLongSpecialValues()
    {
        long[] values = new long[]
        {
            long.MinValue,
            long.MinValue + 1,
            long.MinValue + 2,
            -5003400000000L,
            -4000L,
            -3000L,
            -2000L,
            -1000L,
            -1L,
            0L,
            1L,
            10L,
            300L,
            50006789999999999L,
            long.MaxValue - 2,
            long.MaxValue - 1,
            long.MaxValue
        };
        BytesRef[] encoded = new BytesRef[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            encoded[i] = new BytesRef(new byte[sizeof(long) ]);
            NumericUtils.LongToSortableBytes(values[i], encoded[i].bytes, encoded[i].offset);
            // check forward and back conversion
            AssertEquals("forward and back conversion should generate same long", values[i], NumericUtils.SortableBytesToLong(encoded[i].bytes, encoded[i].offset));
        }

        // check sort order (encoded values should be ascending)
        for (int i = 1; i < encoded.Length; i++)
        {
            AssertTrue("check sort order", encoded[i - 1].CompareTo(encoded[i]) < 0);
        }
    }

    /// <summary>
    /// check extreme values of ints check for correct ordering of the encoded bytes and that values
    /// round-trip.
    /// </summary>
    public virtual void TestIntSpecialValues()
    {
        int[] values = new int[]
        {
            int.MinValue,
            int.MinValue + 1,
            int.MinValue + 2,
            -64765767,
            -4000,
            -3000,
            -2000,
            -1000,
            -1,
            0,
            1,
            10,
            300,
            765878989,
            int.MaxValue - 2,
            int.MaxValue - 1,
            int.MaxValue
        };
        BytesRef[] encoded = new BytesRef[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            encoded[i] = new BytesRef(new byte[sizeof(int)]);
            NumericUtils.IntToSortableBytes(values[i], encoded[i].bytes, encoded[i].offset);
            // check forward and back conversion
            AssertEquals("forward and back conversion should generate same int", values[i], NumericUtils.SortableBytesToInt(encoded[i].bytes, encoded[i].offset));
        }

        // check sort order (encoded values should be ascending)
        for (int i = 1; i < encoded.Length; i++)
        {
            AssertTrue("check sort order", encoded[i - 1].CompareTo(encoded[i]) < 0);
        }
    }

    /// <summary>
    /// check extreme values of big integers (4 bytes) check for correct ordering of the encoded bytes
    /// and that values round-trip.
    /// </summary>
    public virtual void TestBigIntSpecialValues()
    {
        BigInteger[] values = new BigInteger[]
        {
            new BigInteger(int.MinValue),
            new BigInteger(int.MinValue + 1),
            new BigInteger(int.MinValue + 2),
            new BigInteger(-64765767),
            new BigInteger(-4000),
            new BigInteger(-3000),
            new BigInteger(-2000),
            new BigInteger(-1000),
            new BigInteger(-1),
            new BigInteger(0),
            new BigInteger(1),
            new BigInteger(10),
            new BigInteger(300),
            new BigInteger(765878989),
            new BigInteger(int.MaxValue - 2),
            new BigInteger(int.MaxValue - 1),
            new BigInteger(int.MaxValue)
        };
        BytesRef[] encoded = new BytesRef[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            encoded[i] = new BytesRef(new byte[sizeof(int)]);
            NumericUtils.BigIntToSortableBytes(values[i], sizeof(int), encoded[i].bytes, encoded[i].offset);
            // check forward and back conversion
            AssertEquals("forward and back conversion should generate same big integer", values[i], NumericUtils.SortableBytesToBigInt(encoded[i].bytes, encoded[i].offset, sizeof(int)));
        }

        // check sort order (encoded values should be ascending)
        for (int i = 1; i < encoded.Length; i++)
        {
            AssertTrue("check sort order", encoded[i - 1].CompareTo(encoded[i]) < 0);
        }
    }

    /// <summary>
    /// check various sorted values of doubles (including extreme values) check for correct ordering of
    /// the encoded bytes and that values round-trip.
    /// </summary>
    public virtual void TestDoubles()
    {
        double[] values = new double[]
        {
            double.NegativeInfinity,
            -2.3E25,
            -1.0E15,
            -1.0,
            -1.0E-1,
            -1.0E-2,
            -0.0,
            +0.0,
            1.0E-2,
            1.0E-1,
            1.0,
            1.0E15,
            2.3E25,
            double.PositiveInfinity,
            double.NaN
        };
        long[] encoded = new long[values.Length];
        // check forward and back conversion
        for (int i = 0; i < values.Length; i++)
        {
            encoded[i] = NumericUtils.DoubleToSortableLong(values[i]);
            AssertTrue("forward and back conversion should generate same double", DoubleUtils.Compare(values[i], NumericUtils.SortableLongToDouble(encoded[i])) == 0);
        }

        // check sort order (encoded values should be ascending)
        for (int i = 1; i < encoded.Length; i++)
        {
            AssertTrue("check sort order", encoded[i - 1] < encoded[i]);
        }
    }

    public static readonly double[] DOUBLE_NANs = new[]
    {
        double.NaN,
        BitConverter.Int64BitsToDouble(0x7ff0000000000001),
        BitConverter.Int64BitsToDouble(0x7fffffffffffffff),
        BitConverter.Int64BitsToDouble(unchecked((long)0xfff0000000000001)),
        BitConverter.Int64BitsToDouble(unchecked((long)0xffffffffffffffff))
    };
    public virtual void TestSortableDoubleNaN()
    {
        long plusInf = NumericUtils.DoubleToSortableLong(double.PositiveInfinity);
        foreach (double nan in DOUBLE_NANs)
        {
            AssertTrue(double.IsNaN(nan));
            long sortable = NumericUtils.DoubleToSortableLong(nan);
            AssertTrue("Double not sorted correctly: " + nan + ", long repr: " + sortable + ", positive inf.: " + plusInf, sortable > plusInf);
        }
    }

    /// <summary>
    /// check various sorted values of floats (including extreme values) check for correct ordering of
    /// the encoded bytes and that values round-trip.
    /// </summary>
    public virtual void TestFloats()
    {
        float[] values = new float[]
        {
            float.NegativeInfinity,
            -2.3E25F,
            -1.0E15F,
            -1.0F,
            -1.0E-1F,
            -1.0E-2F,
            -0.0F,
            +0.0F,
            1.0E-2F,
            1.0E-1F,
            1.0F,
            1.0E15F,
            2.3E25F,
            float.PositiveInfinity,
            float.NaN
        };
        int[] encoded = new int[values.Length];
        // check forward and back conversion
        for (int i = 0; i < values.Length; i++)
        {
            encoded[i] = NumericUtils.FloatToSortableInt(values[i]);
            AssertTrue("forward and back conversion should generate same float", FloatUtils.Compare(values[i], NumericUtils.SortableIntToFloat(encoded[i])) == 0);
        }

        // check sort order (encoded values should be ascending)
        for (int i = 1; i < encoded.Length; i++)
        {
            AssertTrue("check sort order", encoded[i - 1] < encoded[i]);
        }
    }

    public static readonly float[] FLOAT_NANs = new[]
    {
        float.NaN,
        FloatUtils.IntBitsToFloat(0x7f800001),
        FloatUtils.IntBitsToFloat(0x7fffffff),
        FloatUtils.IntBitsToFloat(unchecked((int)0xff800001)),
        FloatUtils.IntBitsToFloat(unchecked((int)0xffffffff))
    };
    public virtual void TestSortableFloatNaN()
    {
        int plusInf = NumericUtils.FloatToSortableInt(float.PositiveInfinity);
        foreach (float nan in FLOAT_NANs)
        {
            AssertTrue(float.IsNaN(nan));
            int sortable = NumericUtils.FloatToSortableInt(nan);
            AssertTrue("Float not sorted correctly: " + nan + ", int repr: " + sortable + ", positive inf.: " + plusInf, sortable > plusInf);
        }
    }

    public virtual void TestAdd()
    {
        int iters = AtLeast(1000);
        int numBytes = TestUtil.NextInt(Random(), 1, 100);
        for (int iter = 0; iter < iters; iter++)
        {
            BigInteger v1 = NumberUtils.CreateBigInteger(8 * numBytes - 1, Random());
            BigInteger v2 = NumberUtils.CreateBigInteger(8 * numBytes - 1, Random());
            byte[] v1Bytes = new byte[numBytes];
            byte[] v1RawBytes = v1.ToByteArray(isBigEndian: true);
            if (Asserts.Enabled && !(v1RawBytes.Length <= numBytes))
                throw new InvalidOperationException("v1RawBytes.length<=numBytes");
            Array.Copy(v1RawBytes, 0, v1Bytes, v1Bytes.Length - v1RawBytes.Length, v1RawBytes.Length);
            byte[] v2Bytes = new byte[numBytes];
            byte[] v2RawBytes = v2.ToByteArray(isBigEndian: true);
            if (Asserts.Enabled && !(v1RawBytes.Length <= numBytes))
                throw new InvalidOperationException("v1RawBytes.length<=numBytes");
            Array.Copy(v2RawBytes, 0, v2Bytes, v2Bytes.Length - v2RawBytes.Length, v2RawBytes.Length);
            byte[] result = new byte[numBytes];
            NumericUtils.Add(numBytes, 0, v1Bytes, v2Bytes, result);
            BigInteger sum = v1 + v2;
            AssertTrue("sum=" + sum + " v1=" + v1 + " v2=" + v2 + " but result=" + NumberUtils.CreateBigInteger(1, result), sum.Equals(NumberUtils.CreateBigInteger(1, result)));
        }
    }

    public virtual void TestIllegalAdd()
    {
        byte[] bytes = new byte[4];
        DummyArrays.Fill(bytes, (byte)(0xff));
        byte[] one = new byte[4];
        one[3] = 1;
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NumericUtils.Add(4, 0, bytes, one, new byte[4]);
        }));
        AssertEquals("a + b overflows bytesPerDim=4", expected.GetMessage());
    }

    public virtual void TestSubtract()
    {
        int iters = AtLeast(1000);
        int numBytes = TestUtil.NextInt(Random(), 1, 100);
        for (int iter = 0; iter < iters; iter++)
        {
            BigInteger v1 = NumberUtils.CreateBigInteger(8 * numBytes - 1, Random());
            BigInteger v2 = NumberUtils.CreateBigInteger(8 * numBytes - 1, Random());
            if (v1.CompareTo(v2) < 0)
            {
                BigInteger tmp = v1;
                v1 = v2;
                v2 = tmp;
            }

            byte[] v1Bytes = new byte[numBytes];
            byte[] v1RawBytes = v1.ToByteArray(isBigEndian: true);
            if (Asserts.Enabled && !(v1RawBytes.Length <= numBytes))
                throw new InvalidOperationException("length=" + v1RawBytes.Length + " vs numBytes=" + numBytes);
            Array.Copy(v1RawBytes, 0, v1Bytes, v1Bytes.Length - v1RawBytes.Length, v1RawBytes.Length);
            byte[] v2Bytes = new byte[numBytes];
            byte[] v2RawBytes = v2.ToByteArray(isBigEndian: true);
            if (Asserts.Enabled && !(v2RawBytes.Length <= numBytes))
                throw new InvalidOperationException("v2RawBytes.length<=numBytes");
            if (Asserts.Enabled && !(v2RawBytes.Length <= numBytes))
                throw new InvalidOperationException("length=" + v2RawBytes.Length + " vs numBytes=" + numBytes);
            Array.Copy(v2RawBytes, 0, v2Bytes, v2Bytes.Length - v2RawBytes.Length, v2RawBytes.Length);
            byte[] result = new byte[numBytes];
            NumericUtils.Subtract(numBytes, 0, v1Bytes, v2Bytes, result);
            BigInteger diff = v1 - v2;
            AssertTrue("diff=" + diff + " vs result=" + NumberUtils.CreateBigInteger(result) + " v1=" + v1 + " v2=" + v2, diff.Equals(NumberUtils.CreateBigInteger(result)));
        }
    }

    public virtual void TestIllegalSubtract()
    {
        byte[] v1 = new byte[4];
        v1[3] = (byte)(0xf0);
        byte[] v2 = new byte[4];
        v2[3] = (byte)(0xf1);
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            NumericUtils.Subtract(4, 0, v1, v2, new byte[4]);
        }));
        AssertEquals("a < b", expected.GetMessage());
    }

    /// <summary>
    /// test round-trip encoding of random integers
    /// </summary>
    public virtual void TestIntsRoundTrip()
    {
        byte[] encoded = new byte[sizeof(int)];
        for (int i = 0; i < 10000; i++)
        {
            int value = Random().NextInt();
            NumericUtils.IntToSortableBytes(value, encoded, 0);
            AssertEquals(value, NumericUtils.SortableBytesToInt(encoded, 0));
        }
    }

    /// <summary>
    /// test round-trip encoding of random longs
    /// </summary>
    public virtual void TestLongsRoundTrip()
    {
        byte[] encoded = new byte[sizeof(long) ];
        for (int i = 0; i < 10000; i++)
        {
            long value = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue);
            NumericUtils.LongToSortableBytes(value, encoded, 0);
            AssertEquals(value, NumericUtils.SortableBytesToLong(encoded, 0));
        }
    }

    /// <summary>
    /// test round-trip encoding of random floats
    /// </summary>
    public virtual void TestFloatsRoundTrip()
    {
        byte[] encoded = new byte[sizeof(float)];
        for (int i = 0; i < 10000; i++)
        {
            float value = FloatUtils.IntBitsToFloat(Random().NextInt());
            NumericUtils.IntToSortableBytes(NumericUtils.FloatToSortableInt(value), encoded, 0);
            float actual = NumericUtils.SortableIntToFloat(NumericUtils.SortableBytesToInt(encoded, 0));
            AssertEquals(FloatUtils.FloatToIntBits(value), FloatUtils.FloatToIntBits(actual));
        }
    }

    /// <summary>
    /// test round-trip encoding of random doubles
    /// </summary>
    public virtual void TestDoublesRoundTrip()
    {
        byte[] encoded = new byte[sizeof(double)];
        for (int i = 0; i < 10000; i++)
        {
            double value = BitConverter.Int64BitsToDouble(TestUtil.NextLong(Random(), long.MinValue, long.MaxValue));
            NumericUtils.LongToSortableBytes(NumericUtils.DoubleToSortableLong(value), encoded, 0);
            double actual = NumericUtils.SortableLongToDouble(NumericUtils.SortableBytesToLong(encoded, 0));
            AssertEquals(DoubleUtils.DoubleToInt64Bits(value), DoubleUtils.DoubleToInt64Bits(actual));
        }
    }

    /// <summary>
    /// test round-trip encoding of random big integers
    /// </summary>
    public virtual void TestBigIntsRoundTrip()
    {
        for (int i = 0; i < 10000; i++)
        {
            BigInteger value = TestUtil.NextBigInteger(Random(), 16);
            int length = value.ToByteArray(isBigEndian: true).Length;
            // make sure sign extension is tested: sometimes pad to more bytes when encoding.
            int maxLength = TestUtil.NextInt(Random(), length, length + 3);
            byte[] encoded = new byte[maxLength];
            NumericUtils.BigIntToSortableBytes(value, maxLength, encoded, 0);
            AssertEquals(value, NumericUtils.SortableBytesToBigInt(encoded, 0, maxLength));
        }
    }

    /// <summary>
    /// check sort order of random integers consistent with Integer.compare
    /// </summary>
    public virtual void TestIntsCompare()
    {
        BytesRef left = new BytesRef(new byte[sizeof(int)]);
        BytesRef right = new BytesRef(new byte[sizeof(int)]);
        for (int i = 0; i < 10000; i++)
        {
            int leftValue = Random().NextInt();
            NumericUtils.IntToSortableBytes(leftValue, left.bytes, left.offset);
            int rightValue = Random().NextInt();
            NumericUtils.IntToSortableBytes(rightValue, right.bytes, right.offset);
            AssertEquals(Integer.Signum(leftValue.CompareTo(rightValue)), Integer.Signum(left.CompareTo(right)));
        }
    }

    /// <summary>
    /// check sort order of random longs consistent with Long.compare
    /// </summary>
    public virtual void TestLongsCompare()
    {
        BytesRef left = new BytesRef(new byte[sizeof(long) ]);
        BytesRef right = new BytesRef(new byte[sizeof(long) ]);
        for (int i = 0; i < 10000; i++)
        {
            long leftValue = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue);
            NumericUtils.LongToSortableBytes(leftValue, left.bytes, left.offset);
            long rightValue = TestUtil.NextLong(Random(), long.MinValue, long.MaxValue);
            NumericUtils.LongToSortableBytes(rightValue, right.bytes, right.offset);
            AssertEquals(Integer.Signum(leftValue.CompareTo(rightValue)), Integer.Signum(left.CompareTo(right)));
        }
    }

    /// <summary>
    /// check sort order of random floats consistent with Float.compare
    /// </summary>
    public virtual void TestFloatsCompare()
    {
        BytesRef left = new BytesRef(new byte[sizeof(float)]);
        BytesRef right = new BytesRef(new byte[sizeof(float)]);
        for (int i = 0; i < 10000; i++)
        {
            float leftValue = FloatUtils.IntBitsToFloat(Random().NextInt());
            NumericUtils.IntToSortableBytes(NumericUtils.FloatToSortableInt(leftValue), left.bytes, left.offset);
            float rightValue = FloatUtils.IntBitsToFloat(Random().NextInt());
            NumericUtils.IntToSortableBytes(NumericUtils.FloatToSortableInt(rightValue), right.bytes, right.offset);
            AssertEquals(Integer.Signum(FloatUtils.Compare(leftValue, rightValue)), Integer.Signum(left.CompareTo(right)));
        }
    }

    /// <summary>
    /// check sort order of random doubles consistent with Double.compare
    /// </summary>
    public virtual void TestDoublesCompare()
    {
        BytesRef left = new BytesRef(new byte[sizeof(double)]);
        BytesRef right = new BytesRef(new byte[sizeof(double)]);
        for (int i = 0; i < 10000; i++)
        {
            double leftValue = BitConverter.Int64BitsToDouble(TestUtil.NextLong(Random(), long.MinValue, long.MaxValue));
            NumericUtils.LongToSortableBytes(NumericUtils.DoubleToSortableLong(leftValue), left.bytes, left.offset);
            double rightValue = BitConverter.Int64BitsToDouble(TestUtil.NextLong(Random(), long.MinValue, long.MaxValue));
            NumericUtils.LongToSortableBytes(NumericUtils.DoubleToSortableLong(rightValue), right.bytes, right.offset);
            AssertEquals(Integer.Signum(DoubleUtils.Compare(leftValue, rightValue)), Integer.Signum(left.CompareTo(right)));
        }
    }

    /// <summary>
    /// check sort order of random bigintegers consistent with BigInteger.compareTo
    /// </summary>
    public virtual void TestBigIntsCompare()
    {
        for (int i = 0; i < 10000; i++)
        {
            int maxLength = TestUtil.NextInt(Random(), 1, 16);
            BigInteger leftValue = TestUtil.NextBigInteger(Random(), maxLength);
            BytesRef left = new BytesRef(new byte[maxLength]);
            NumericUtils.BigIntToSortableBytes(leftValue, maxLength, left.bytes, left.offset);
            BigInteger rightValue = TestUtil.NextBigInteger(Random(), maxLength);
            BytesRef right = new BytesRef(new byte[maxLength]);
            NumericUtils.BigIntToSortableBytes(rightValue, maxLength, right.bytes, right.offset);
            AssertEquals(Integer.Signum(leftValue.CompareTo(rightValue)), Integer.Signum(left.CompareTo(right)));
        }
    }
}