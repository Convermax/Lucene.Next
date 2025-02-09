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
public class TestSmallFloat : LuceneTestCase
{
    // original lucene byteToFloat
    internal static float Orig_byteToFloat(byte b)
    {
        if (b == 0)
            return 0.0F;
        int mantissa = b & 7;
        int exponent = (b >> 3) & 31;
        int bits = ((exponent + (63 - 15)) << 24) | (mantissa << 21);
        return FloatUtils.IntBitsToFloat(bits);
    }

    // original lucene floatToByte (since lucene 1.3)
    internal static byte Orig_floatToByte_v13(float f)
    {
        if (f < 0.0F)
            f = 0.0F;
        if (f == 0.0F)
            return 0;
        // parse float into parts
        int bits = FloatUtils.FloatToIntBits(f);
        int mantissa = (bits & 0xffffff) >> 21;
        int exponent = (((bits >> 24) & 0x7f) - 63) + 15;
        if (exponent > 31)
        {
            // overflow: use max value
            exponent = 31;
            mantissa = 7;
        }

        if (exponent < 0)
        {
            // underflow: use min value
            exponent = 0;
            mantissa = 1;
        }

        // pack into a byte
        return (byte)(((exponent << 3) | mantissa));
    }

    // This is the original lucene floatToBytes (from v1.3)
    // except with the underflow detection bug fixed for values like 5.8123817E-10f
    internal static byte Orig_floatToByte(float f)
    {
        if (f < 0.0F)
            f = 0.0F;
        if (f == 0.0F)
            return 0;
        // parse float into parts
        int bits = FloatUtils.FloatToIntBits(f);
        int mantissa = (bits & 0xffffff) >> 21;
        int exponent = (((bits >> 24) & 0x7f) - 63) + 15;
        if (exponent > 31)
        {
            // overflow: use max value
            exponent = 31;
            mantissa = 7;
        }

        if (exponent < 0 || exponent == 0 && mantissa == 0)
        {
            // underflow: use min value
            exponent = 0;
            mantissa = 1;
        }

        // pack into a byte
        return (byte)(((exponent << 3) | mantissa));
    }

    public virtual void TestByteToFloat()
    {
        for (int i = 0; i < 256; i++)
        {
            float f1 = Orig_byteToFloat((byte)(i));
            float f2 = SmallFloat.ByteToFloat((byte)(i), 3, 15);
            float f3 = SmallFloat.Byte315ToFloat((byte)(i));
            AssertEquals(f1, f2, 0.0);
            AssertEquals(f2, f3, 0.0);
        }
    }

    public virtual void TestFloatToByte()
    {
        // verify the old bug (see LUCENE-2937)
        AssertEquals(0, Orig_floatToByte_v13(5.8123817E-10F));
        // verify it's fixed in this test code
        AssertEquals(1, Orig_floatToByte(5.8123817E-10F));
        // verify it's fixed
        AssertEquals(1, SmallFloat.FloatToByte315(5.8123817E-10F));
        // test some constants
        AssertEquals(0, SmallFloat.FloatToByte315(0));
        AssertEquals(1, SmallFloat.FloatToByte315(float.MinValue)); // underflow rounds up to smallest positive
        AssertEquals(255, SmallFloat.FloatToByte315(float.MaxValue) & ((byte) 0xff)); // overflow rounds down to largest positive
        AssertEquals(255, SmallFloat.FloatToByte315(float.PositiveInfinity) & 0xff);
        // all negatives map to 0
        AssertEquals(0, SmallFloat.FloatToByte315(-float.MinValue));
        AssertEquals(0, SmallFloat.FloatToByte315(-float.MaxValue));
        AssertEquals(0, SmallFloat.FloatToByte315(float.NegativeInfinity));
        // up iterations for more exhaustive test after changing something
        int num = AtLeast(100000);
        for (int i = 0; i < num; i++)
        {
            float f = FloatUtils.IntBitsToFloat(Random().NextInt());
            // skip NaN
            if (float.IsNaN(f))
                continue;
            byte b1 = Orig_floatToByte(f);
            byte b2 = SmallFloat.FloatToByte(f, 3, 15);
            byte b3 = SmallFloat.FloatToByte315(f);
            AssertEquals(b1, b2);
            AssertEquals(b2, b3);
        }
    }

    public virtual void TestInt4()
    {
        for (int i = 0; i <= 16; ++i)
        {
            // all values in 0-16 are encoded accurately
            AssertEquals(i, SmallFloat.Int4ToLong(SmallFloat.LongToInt4(i)));
        }

        int maxEncoded = SmallFloat.LongToInt4(long.MaxValue);
        for (int i = 1; i < maxEncoded; ++i)
        {
            AssertTrue(SmallFloat.Int4ToLong(i) > SmallFloat.Int4ToLong(i - 1));
        }

        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            long l = TestUtil.NextLong(Random(), 0, 1L << TestUtil.NextInt(Random(), 5, 61));
            int numBits = 64 - LongUtils.NumberOfLeadingZeros(l);
            long expected = l;
            if (numBits > 4)
            {
                long mask = ~0L << (numBits - 4);
                expected &= mask;
            }

            long l2 = SmallFloat.Int4ToLong(SmallFloat.LongToInt4(l));
            AssertEquals(expected, l2);
        }
    }

    public virtual void TestByte4()
    {
        int[] decoded = new int[256];
        for (int b = 0; b < 256; ++b)
        {
            decoded[b] = SmallFloat.Byte4ToInt((byte)(b));
            AssertEquals((byte)(b), SmallFloat.IntToByte4(decoded[b]));
        }

        for (int i = 1; i < 256; ++i)
        {
            AssertTrue(decoded[i] > decoded[i - 1]);
        }

        AssertEquals((byte)(255), SmallFloat.IntToByte4(int.MaxValue));
        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; ++iter)
        {
            int i = Random().NextInt(1 << TestUtil.NextInt(Random(), 5, 30));
            int idx = DummyArrays.BinarySearch(decoded, i);
            if (idx < 0)
            {
                idx = -2 - idx;
            }

            AssertTrue(decoded[idx] <= i);
            AssertEquals((byte)(idx), SmallFloat.IntToByte4(i));
        }
    }

    [SkippableFact("One-time test.")]
    public virtual void TestAllFloats()
    {
        for (int i = int.MinValue;; i++)
        {
            float f = FloatUtils.IntBitsToFloat(i);
            if (!float.IsNaN(f))
            {
                byte b1 = Orig_floatToByte(f);
                byte b2 = SmallFloat.FloatToByte315(f);
                if (b1 != b2 || b2 == 0 && f > 0)
                {
                    Fail("Failed floatToByte315 for float " + f + " source bits=" + Integer.ToHexString(i) + " float raw bits=" + Integer.ToHexString(FloatUtils.FloatToRawIntBits(i)));
                }
            }

            if (i == int.MaxValue)
                break;
        }
    }
}