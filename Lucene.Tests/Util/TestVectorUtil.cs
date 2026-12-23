using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Search;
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
public class TestVectorUtil : LuceneTestCase
{
    public static readonly double DELTA = 1E-4;
    public virtual void TestBasicDotProduct()
    {
        AssertEquals(5, VectorUtil.DotProduct(new float[] { 1, 2, 3 }, new float[] { -10, 0, 5 }), 0);
    }

    public virtual void TestSelfDotProduct()
    {
        // the dot product of a vector with itself is equal to the sum of the squares of its components
        float[] v = RandomVector();
        AssertEquals(L2(v), VectorUtil.DotProduct(v, v), DELTA);
    }

    public virtual void TestOrthogonalDotProduct()
    {
        // the dot product of two perpendicular vectors is 0
        float[] v = new float[2];
        v[0] = Random().NextInt(100);
        v[1] = Random().NextInt(100);
        float[] u = new float[2];
        u[0] = v[1];
        u[1] = -v[0];
        AssertEquals(0, VectorUtil.DotProduct(u, v), DELTA);
    }

    public virtual void TestDotProductThrowsForDimensionMismatch()
    {
        float[] v = new float[]
        {
            1,
            0,
            0
        }, u = new float[]
        {
            0,
            1
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => VectorUtil.DotProduct(u, v)));
    }

    public virtual void TestSelfSquareDistance()
    {
        // the l2 distance of a vector with itself is zero
        float[] v = RandomVector();
        AssertEquals(0, VectorUtil.SquareDistance(v, v), DELTA);
    }

    public virtual void TestBasicSquareDistance()
    {
        AssertEquals(12, VectorUtil.SquareDistance(new float[] { 1, 2, 3 }, new float[] { -1, 0, 5 }), 0);
    }

    public virtual void TestSquareDistanceThrowsForDimensionMismatch()
    {
        float[] v = new float[]
        {
            1,
            0,
            0
        }, u = new float[]
        {
            0,
            1
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => VectorUtil.SquareDistance(u, v)));
    }

    public virtual void TestRandomSquareDistance()
    {
        // the square distance of a vector with its inverse is equal to four times the sum of squares of
        // its components
        float[] v = RandomVector();
        float[] u = Negative(v);
        AssertEquals(4 * L2(v), VectorUtil.SquareDistance(u, v), DELTA);
    }

    public virtual void TestBasicCosine()
    {
        AssertEquals(0.11952F, VectorUtil.Cosine(new float[] { 1, 2, 3 }, new float[] { -10, 0, 5 }), DELTA);
    }

    public virtual void TestSelfCosine()
    {
        // the dot product of a vector with itself is always equal to 1
        float[] v = RandomVector();
        // ensure the vector is non-zero so that cosine is defined
        v[0] = Random().NextFloat() + 0.01F;
        AssertEquals(1.0F, VectorUtil.Cosine(v, v), DELTA);
    }

    public virtual void TestOrthogonalCosine()
    {
        // the cosine of two perpendicular vectors is 0
        float[] v = new float[2];
        v[0] = Random().NextInt(100);
        // ensure the vector is non-zero so that cosine is defined
        v[1] = Random().NextInt(1, 100);
        float[] u = new float[2];
        u[0] = v[1];
        u[1] = -v[0];
        AssertEquals(0, VectorUtil.Cosine(u, v), DELTA);
    }

    public virtual void TestCosineThrowsForDimensionMismatch()
    {
        float[] v = new float[]
        {
            1,
            0,
            0
        }, u = new float[]
        {
            0,
            1
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => VectorUtil.Cosine(u, v)));
    }

    public virtual void TestNormalize()
    {
        float[] v = RandomVector();
        // ensure vector is not all zeroes
        v[Random().NextInt(v.Length)] = 1;
        VectorUtil.L2normalize(v);
        AssertEquals(1F, L2(v), DELTA);
    }

    public virtual void TestNormalizeZeroThrows()
    {
        float[] v = new float[]
        {
            0,
            0,
            0
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => VectorUtil.L2normalize(v)));
    }

    public virtual void TestCheckFiniteFloat16()
    {
        // finite vector passes and returns the same array
        short[] finite = new[] { FloatUtils.FloatToFloat16(-1.5F), FloatUtils.FloatToFloat16(0F), FloatUtils.FloatToFloat16(3.25F), (short)0x7BFF, /* largest finite float16 (65504) */ unchecked((short) 0xFBFF) /* most negative finite float16 (-65504) */ };
        AssertSame(finite, VectorUtil.CheckFiniteFloat16(finite));

        // +Infinity
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => VectorUtil.CheckFiniteFloat16(new short[] { FloatUtils.FloatToFloat16(1F), (short)0x7C00 }));
        AssertTrue(e.GetMessage(), e.GetMessage().Contains("non-finite float16 value at vector[1]"));

        // -Infinity
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => VectorUtil.CheckFiniteFloat16(new short[] { unchecked((short)0xFC00) }));

        // NaN (any non-zero mantissa with all exponent bits set)
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => VectorUtil.CheckFiniteFloat16(new short[] { (short)0x7E00 }));
    }

    public virtual void TestNormalizeToUnitInterval()
    {
        for (int i = 0; i < 100; i++)
        {
            // Generates a float in the range [-1.0, 1.0)
            float f = Random().NextFloat() * 2 - 1;
            float v = VectorUtil.NormalizeToUnitInterval(f);
            AssertTrue(v >= 0);
            AssertTrue(v <= 1);
            AssertEquals(Math.Max((1 + f) / 2, 0), v, 0.0F);
        }
    }

    public virtual void TestExtremeNumerics()
    {
        float[] v1 = new float[1536];
        float[] v2 = new float[1536];
        for (int i = 0; i < 1536; i++)
        {
            v1[i] = 0.888888F;
            v2[i] = -0.777777F;
        }

        foreach (VectorSimilarityFunction vectorSimilarityFunction in Enum.GetValues<VectorSimilarityFunction>())
        {
            float v = vectorSimilarityFunction.Compare(v1, v2);
            AssertTrue(vectorSimilarityFunction + " expected >=0 got:" + v, v >= 0);
        }
    }

    private static float L2(float[] v)
    {
        float l2 = 0;
        foreach (float x in v)
        {
            l2 += x * x;
        }

        return l2;
    }

    private static float[] Negative(float[] v)
    {
        float[] u = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            u[i] = -v[i];
        }

        return u;
    }

    private static byte[] Negative(byte[] v)
    {
        byte[] u = new byte[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            // what is (byte) -(-128)? 127?
            u[i] = (byte)(-v[i]);
        }

        return u;
    }

    private static float L2(byte[] v)
    {
        float l2 = 0;
        for (int i = 0; i < v.Length; i++)
        {
            l2 += (sbyte)v[i] * (sbyte)v[i];
        }

        return l2;
    }

    private static float Uint8L2(byte[] v)
    {
        float l2 = 0;
        for (int i = 0; i < v.Length; i++)
        {
            l2 += (uint)(v[i]) * (uint)(v[i]);
        }

        return l2;
    }

    private static float[] RandomVector()
    {
        return RandomVector(Random().NextInt(100) + 1);
    }

    public static float[] RandomVector(int dim)
    {
        float[] v = new float[dim];
        Random random = Random();
        for (int i = 0; i < dim; i++)
        {
            v[i] = random.NextFloat();
        }

        return v;
    }

    public static short[] RandomVectorFloat16(int dim)
    {
        short[] v = new short[dim];
        Random random = Random();
        for (int i = 0; i < dim; i++)
        {
            v[i] = FloatUtils.FloatToFloat16(random.NextFloat());
        }

        return v;
    }

    private static byte[] RandomVectorBytes()
    {
        BytesRef v = TestUtil.RandomBinaryTerm(Random(), TestUtil.NextInt(Random(), 1, 100));
        // clip at -127 to avoid overflow
        for (int i = v.offset; i < v.offset + v.length; i++)
        {
            if (v.bytes[i] == unchecked((byte)-128))
            {
                v.bytes[i] = unchecked((byte)-127);
            }
        }

        if (Asserts.Enabled && !(v.offset == 0))
            throw new InvalidOperationException("v.offset==0");
        return v.bytes;
    }

    public static byte[] RandomVectorBytes(int dim)
    {
        BytesRef v = TestUtil.RandomBinaryTerm(Random(), dim);
        // clip at -127 to avoid overflow
        for (int i = v.offset; i < v.offset + v.length; i++)
        {
            if (v.bytes[i] == unchecked((byte)-128))
            {
                v.bytes[i] = unchecked((byte)-127);
            }
        }

        return v.bytes;
    }

    public virtual void TestBasicDotProductBytes()
    {
        byte[] a = new byte[]
        {
            1,
            2,
            3
        };
        byte[] b = new byte[]
        {
            unchecked((byte)-10),
            0,
            5
        };
        AssertEquals(5, VectorUtil.DotProduct(a, b), 0);
        float denom = a.Length * (1 << 15);
        AssertEquals(0.5 + 5 / denom, VectorUtil.DotProductScore(a, b), DELTA);
        // dot product 0 maps to dotProductScore 0.5
        byte[] zero = new byte[]
        {
            0,
            0,
            0
        };
        AssertEquals(0.5, VectorUtil.DotProductScore(a, zero), DELTA);
        byte[] min = new byte[]
        {
            unchecked((byte)-128),
            unchecked((byte)-128)
        };
        byte[] max = new byte[]
        {
            127,
            127
        };
        // minimum dot product score is not quite zero because 127 < 128
        AssertEquals(0.0039, VectorUtil.DotProductScore(min, max), DELTA);
        // maximum dot product score
        AssertEquals(1, VectorUtil.DotProductScore(min, min), DELTA);
    }

    public virtual void TestSelfDotProductBytes()
    {
        // the dot product of a vector with itself is equal to the sum of the squares of its components
        byte[] v = RandomVectorBytes();
        AssertEquals(L2(v), VectorUtil.DotProduct(v, v), DELTA);
    }

    public virtual void TestOrthogonalDotProductBytes()
    {
        // the dot product of two perpendicular vectors is 0
        byte[] a = new byte[2];
        a[0] = (byte)(Random().NextInt(100));
        a[1] = (byte)(Random().NextInt(100));
        byte[] b = new byte[2];
        b[0] = a[1];
        b[1] = (byte)(-a[0]);
        AssertEquals(0, VectorUtil.DotProduct(a, b), DELTA);
    }

    public virtual void TestSelfSquareDistanceBytes()
    {
        // the l2 distance of a vector with itself is zero
        byte[] v = RandomVectorBytes();
        AssertEquals(0, VectorUtil.SquareDistance(v, v), DELTA);
    }

    public virtual void TestBasicSquareDistanceBytes()
    {
        AssertEquals(12, VectorUtil.SquareDistance(new byte[] { 1, 2, 3 }, new byte[] { unchecked((byte)-1), 0, 5 }), 0);
    }

    public virtual void TestRandomSquareDistanceBytes()
    {
        // the square distance of a vector with its inverse is equal to four times the sum of squares of
        // its components
        byte[] v = RandomVectorBytes();
        byte[] u = Negative(v);
        AssertEquals(4 * L2(v), VectorUtil.SquareDistance(u, v), DELTA);
    }

    public virtual void TestBasicDotProductUint8()
    {
        byte[] a = new byte[]
        {
            1,
            2,
            3
        };
        byte[] b = new byte[]
        {
            unchecked((byte)-10),
            0,
            5
        };
        AssertEquals(261, VectorUtil.Uint8DotProduct(a, b), 0);
        byte[] min = new byte[]
        {
            unchecked((byte)-128),
            unchecked((byte)-128)
        };
        byte[] max = new byte[]
        {
            127,
            127
        };
        AssertEquals(32512, VectorUtil.Uint8DotProduct(min, max), DELTA);
    }

    public virtual void TestSelfDotProductUint8()
    {
        // the dot product of a vector with itself is equal to the sum of the squares of its components
        byte[] v = RandomVectorBytes();
        AssertEquals(Uint8L2(v), VectorUtil.Uint8DotProduct(v, v), DELTA);
    }

    public virtual void TestSelfSquareDistanceUint8()
    {
        // the l2 distance of a vector with itself is zero
        byte[] v = RandomVectorBytes();
        AssertEquals(0, VectorUtil.Uint8SquareDistance(v, v), DELTA);
    }

    public virtual void TestBasicSquareDistanceUint8()
    {
        AssertEquals(64524, VectorUtil.Uint8SquareDistance(new byte[] { 1, 2, 3 }, new byte[] { unchecked((byte)-1), 0, 5 }), 0);
    }

    public virtual void TestBasicCosineBytes()
    {
        AssertEquals(0.11952F, VectorUtil.Cosine(new byte[] { 1, 2, 3 }, new byte[] { unchecked((byte)-10), 0, 5 }), DELTA);
    }

    public virtual void TestSelfCosineBytes()
    {
        // the dot product of a vector with itself is always equal to 1
        byte[] v = RandomVectorBytes();
        // ensure the vector is non-zero so that cosine is defined
        v[0] = (byte)((Random().NextInt(126) + 1));
        AssertEquals(1.0F, VectorUtil.Cosine(v, v), DELTA);
    }

    public virtual void TestOrthogonalCosineBytes()
    {
        // the cosine of two perpendicular vectors is 0
        float[] v = new float[2];
        v[0] = Random().NextInt(100);
        // ensure the vector is non-zero so that cosine is defined
        v[1] = Random().NextInt(1, 100);
        float[] u = new float[2];
        u[0] = v[1];
        u[1] = -v[0];
        AssertEquals(0, VectorUtil.Cosine(u, v), DELTA);
    }

    public delegate int ToIntBiFunction(byte[] a, byte[] b);

    public virtual void TestBasicXorBitCount()
    {
        TestBasicXorBitCountImpl(VectorUtil.XorBitCount);
        TestBasicXorBitCountImpl(VectorUtil.XorBitCountInt);
        TestBasicXorBitCountImpl(VectorUtil.XorBitCountLong);
        // test sanity
        TestBasicXorBitCountImpl(TestVectorUtil.XorBitCount);
    }

    internal virtual void TestBasicXorBitCountImpl(ToIntBiFunction xorBitCount)
    {
        AssertEquals(0, xorBitCount(new byte[] { 1 }, new byte[] { 1 }));
        AssertEquals(0, xorBitCount(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 3 }));
        AssertEquals(1, xorBitCount(new byte[] { 1, 2, 3 }, new byte[] { 0, 2, 3 }));
        AssertEquals(2, xorBitCount(new byte[] { 1, 2, 3 }, new byte[] { 0, 6, 3 }));
        AssertEquals(3, xorBitCount(new byte[] { 1, 2, 3 }, new byte[] { 0, 6, 7 }));
        AssertEquals(4, xorBitCount(new byte[] { 1, 2, 3 }, new byte[] { 2, 6, 7 }));
        // 32-bit / int boundary
        AssertEquals(0, xorBitCount(new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 2, 3, 4 }));
        AssertEquals(1, xorBitCount(new byte[] { 1, 2, 3, 4 }, new byte[] { 0, 2, 3, 4 }));
        AssertEquals(0, xorBitCount(new byte[] { 1, 2, 3, 4, 5 }, new byte[] { 1, 2, 3, 4, 5 }));
        AssertEquals(1, xorBitCount(new byte[] { 1, 2, 3, 4, 5 }, new byte[] { 0, 2, 3, 4, 5 }));
        // 64-bit / long boundary
        AssertEquals(0, xorBitCount(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        AssertEquals(1, xorBitCount(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new byte[] { 0, 2, 3, 4, 5, 6, 7, 8 }));
        AssertEquals(0, xorBitCount(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
        AssertEquals(1, xorBitCount(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new byte[] { 0, 2, 3, 4, 5, 6, 7, 8, 9 }));
    }

    public virtual void TestXorBitCount()
    {
        int iterations = AtLeast(100);
        for (int i = 0; i < iterations; i++)
        {
            int size = Random().NextInt(1024);
            byte[] a = new byte[size];
            byte[] b = new byte[size];
            Random().NextBytes(a);
            Random().NextBytes(b);
            int expected = XorBitCount(a, b);
            AssertEquals(expected, VectorUtil.XorBitCount(a, b));
            AssertEquals(expected, VectorUtil.XorBitCountInt(a, b));
            AssertEquals(expected, VectorUtil.XorBitCountLong(a, b));
        }
    }

    private static int XorBitCount(byte[] a, byte[] b)
    {
        int res = 0;
        for (int i = 0; i < a.Length; i++)
        {
            byte x = a[i];
            byte y = b[i];
            for (int j = 0; j < (sizeof(byte) * 8); j++)
            {
                if (x == y)
                    break;
                if ((x & 0x01) != (y & 0x01))
                    res++;
                x = (byte)(((x & 0xFF) >> 1));
                y = (byte)(((y & 0xFF) >> 1));
            }
        }

        return res;
    }

    public virtual void TestFindNextGEQ()
    {
        int padding = TestUtil.NextInt(Random(), 0, 5);
        int[] values = new int[128 + padding];
        int v = 0;
        for (int i = 0; i < 128; ++i)
        {
            v += TestUtil.NextInt(Random(), 1, 1000);
            values[i] = v;
        }

        // Now duel with slowFindFirstGreater
        for (int iter = 0; iter < 1000; ++iter)
        {
            int from = TestUtil.NextInt(Random(), 0, 127);
            int target = TestUtil.NextInt(Random(), values[from], Math.Max(values[from], values[127])) + Random().NextInt(10) - 5;
            AssertEquals(SlowFindNextGEQ(values, 128, target, from), VectorUtil.FindNextGEQ(values, target, from, 128));
        }
    }

    private static int SlowFindNextGEQ(int[] buffer, int length, int target, int from)
    {
        for (int i = from; i < length; ++i)
        {
            if (buffer[i] >= target)
            {
                return i;
            }
        }

        return length;
    }

    public virtual void TestFilterByScore()
    {
        for (int iter = 0; iter < 1000; ++iter)
        {
            int padding = TestUtil.NextInt(Random(), 0, 5);
            DocAndScoreAccBuffer b1 = new DocAndScoreAccBuffer();
            DocAndScoreAccBuffer b2 = new DocAndScoreAccBuffer();
            b1.GrowNoCopy(128 + padding);
            b2.GrowNoCopy(128 + padding);
            int doc = 0;
            for (int i = 0; i < 128 + padding; ++i)
            {
                doc += TestUtil.NextInt(Random(), 1, 1000);
                b1.docs[i] = b2.docs[i] = doc;
                b1.scores[i] = b2.scores[i] = Random().NextDouble();
            }

            double minScoreInclusive = Random().NextDouble();
            int upTo = TestUtil.NextInt(Random(), 0, 127);
            b1.size = SlowFilterByScore(b1.docs, b1.scores, minScoreInclusive, upTo);
            b2.size = VectorUtil.FilterByScore(b2.docs, b2.scores, minScoreInclusive, upTo);
            AssertEquals(b1.size, b2.size);
            AssertTrue(DummyArrays.Equals(b1.docs, 0, b1.size, b2.docs, 0, b2.size));
            // two double array should be exactly the same, so just use simple DummyArrays.equals
            AssertTrue(DummyArrays.Equals(b1.scores, 0, b1.size, b2.scores, 0, b2.size));
        }
    }

    private static int SlowFilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        int newSize = 0;
        for (int i = 0; i < upTo; i++)
        {
            if (scoreBuffer[i] >= minScoreInclusive)
            {
                docBuffer[newSize] = docBuffer[i];
                scoreBuffer[newSize] = scoreBuffer[i];
                newSize++;
            }
        }

        return newSize;
    }

    public virtual void TestInt4BitDotProductInvariants()
    {
        int iterations = AtLeast(10);
        for (int i = 0; i < iterations; i++)
        {
            int size = RandomIntBetween(Random(), 1, 10);
            var d = new byte[size];
            var q = new byte[size * 4 - 1];
            ExpectThrows(typeof(ArgumentException), (() => VectorUtil.Int4BitDotProduct(q, d)));
        }
    }

    public virtual void TestInt4DibitDotProductInvariants()
    {
        int iterations = AtLeast(10);
        for (int i = 0; i < iterations; i++)
        {
            int size = RandomIntBetween(Random(), 1, 10);
            var d = new byte[size];
            var q = new byte[size * 2 - 1];
            ExpectThrows(typeof(ArgumentException), (() => VectorUtil.Int4DibitDotProduct(q, d)));
        }
    }

    internal static readonly VectorizationProvider defaultedProvider = BaseVectorizationTestCase.DefaultProvider();
    internal static readonly VectorizationProvider defOrPanamaProvider = BaseVectorizationTestCase.MaybePanamaOrNativeProvider();
    public virtual void TestBasicInt4BitDotProduct()
    {
        TestBasicInt4BitDotProductImpl(VectorUtil.Int4BitDotProduct);
        TestBasicInt4BitDotProductImpl(defaultedProvider.GetVectorUtilSupport().Int4BitDotProduct);
        TestBasicInt4BitDotProductImpl(defOrPanamaProvider.GetVectorUtilSupport().Int4BitDotProduct);
    }

    public delegate long Int4BitDotProduct(byte[] q, byte[] d);

    internal virtual void TestBasicInt4BitDotProductImpl(Int4BitDotProduct Int4BitDotProductFunc)
    {
        AssertEquals(15L, Int4BitDotProductFunc(new byte[] { 1, 1, 1, 1 }, new byte[] { 1 }));
        AssertEquals(30L, Int4BitDotProductFunc(new byte[] { 1, 2, 1, 2, 1, 2, 1, 2 }, new byte[] { 1, 2 }));
        var d = new byte[]
        {
            1,
            2,
            3
        };
        var q = new byte[]
        {
            1,
            2,
            3,
            1,
            2,
            3,
            1,
            2,
            3,
            1,
            2,
            3
        };
        // 4 + 8 + 16 + 32
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 60L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==60L");
        AssertEquals(60L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            1,
            2,
            3,
            4,
            1,
            2,
            3,
            4,
            1,
            2,
            3,
            4
        };
        // 5 + 10 + 20 + 40
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 75L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==75L");
        AssertEquals(75L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4,
            5
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            1,
            2,
            3,
            4,
            5,
            1,
            2,
            3,
            4,
            5,
            1,
            2,
            3,
            4,
            5
        };
        // 7 + 14 + 28 + 56
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 105L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==105L");
        AssertEquals(105L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            1,
            2,
            3,
            4,
            5,
            6,
            1,
            2,
            3,
            4,
            5,
            6,
            1,
            2,
            3,
            4,
            5,
            6
        };
        // 9 + 18 + 36 + 72
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 135L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==135L");
        AssertEquals(135L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            1,
            2,
            3,
            4,
            5,
            6,
            7
        };
        // 12 + 24 + 48 + 96
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 180L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==180L");
        AssertEquals(180L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8
        };
        // 13 + 26 + 52 + 104
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 195L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==195L");
        AssertEquals(195L, Int4BitDotProductFunc(q, d));
        d = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9
        };
        q = new byte[]
        {
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9,
            1,
            2,
            3,
            4,
            5,
            6,
            7,
            8,
            9
        };
        // 15 + 30 + 60 + 120
        if (Asserts.Enabled && !(ScalarInt4BitDotProduct(q, d) == 225L))
            throw new InvalidOperationException("ScalarInt4BitDotProduct(q,d)==225L");
        AssertEquals(225L, Int4BitDotProductFunc(q, d));
    }

    public virtual void TestInt4BitDotProduct()
    {
        TestInt4BitDotProductImpl(VectorUtil.Int4BitDotProduct);
        TestInt4BitDotProductImpl(defaultedProvider.GetVectorUtilSupport().Int4BitDotProduct);
        TestInt4BitDotProductImpl(defOrPanamaProvider.GetVectorUtilSupport().Int4BitDotProduct);
    }

    internal virtual void TestInt4BitDotProductImpl(Int4BitDotProduct Int4BitDotProductFunc)
    {
        int iterations = AtLeast(50);
        for (int i = 0; i < iterations; i++)
        {
            int size = Random().NextInt(5000);
            var d = new byte[size];
            var q = new byte[size * 4];
            Random().NextBytes(d);
            Random().NextBytes(q);
            AssertEquals(ScalarInt4BitDotProduct(q, d), Int4BitDotProductFunc(q, d));
            DummyArrays.Fill(d, (byte)sbyte.MaxValue);
            DummyArrays.Fill(q, (byte)sbyte.MaxValue);
            AssertEquals(ScalarInt4BitDotProduct(q, d), Int4BitDotProductFunc(q, d));
            DummyArrays.Fill(d, unchecked((byte)sbyte.MinValue));
            DummyArrays.Fill(q, unchecked((byte)sbyte.MinValue));
            AssertEquals(ScalarInt4BitDotProduct(q, d), Int4BitDotProductFunc(q, d));
        }
    }

    internal static int ScalarInt4BitDotProduct(byte[] q, byte[] d)
    {
        int res = 0;
        for (int i = 0; i < 4; i++)
        {
            res += (Popcount(q, i * d.Length, d, d.Length) << i);
        }

        return res;
    }

    public virtual void TestBasicInt4DibitDotProduct()
    {
        TestBasicInt4DibitDotProductImpl(VectorUtil.Int4DibitDotProduct);
        TestBasicInt4DibitDotProductImpl(defaultedProvider.GetVectorUtilSupport().Int4DibitDotProduct);
        TestBasicInt4DibitDotProductImpl(defOrPanamaProvider.GetVectorUtilSupport().Int4DibitDotProduct);
    }

    public delegate long Int4DibitDotProduct(byte[] q, byte[] d);

    internal virtual void TestBasicInt4DibitDotProductImpl(Int4DibitDotProduct int4DibitDotProductFunc)
    {
        // q is 4 stripes, d is 2 stripes (lower bits first, then upper bits)
        AssertEquals(45L, int4DibitDotProductFunc(new byte[] { 1, 1, 1, 1 }, new byte[] { 1, 1 }));
        AssertEquals(90L, int4DibitDotProductFunc(new byte[] { 3, 3, 3, 3 }, new byte[] { 3, 3 }));
        AssertEquals(1L, int4DibitDotProductFunc(new byte[] { 1, 2, 4, 8 }, new byte[] { 1, 0 }));
        // Multi-stripe deterministic cases (stripe sizes 2 and 3)
        AssertEquals(90L, int4DibitDotProductFunc(new byte[] { 1, 2, 1, 2, 1, 2, 1, 2 }, new byte[] { 1, 2, 1, 2 }));
        AssertEquals(180L, int4DibitDotProductFunc(new byte[] { 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3 }, new byte[] { 1, 2, 3, 1, 2, 3 }));
    }

    public virtual void TestInt4DibitDotProduct()
    {
        TestInt4DibitDotProductImpl(VectorUtil.Int4DibitDotProduct);
        TestInt4DibitDotProductImpl(defaultedProvider.GetVectorUtilSupport().Int4DibitDotProduct);
        TestInt4DibitDotProductImpl(defOrPanamaProvider.GetVectorUtilSupport().Int4DibitDotProduct);
    }

    internal virtual void TestInt4DibitDotProductImpl(Int4DibitDotProduct int4DibitDotProductFunc)
    {
        int iterations = AtLeast(50);
        for (int i = 0; i < iterations; i++)
        {
            int size = Random().NextInt(5000);
            var d = new byte[size];
            var q = new byte[size * 2];
            Random().NextBytes(d);
            Random().NextBytes(q);
            AssertEquals(ScalarInt4DibitDotProduct(q, d), int4DibitDotProductFunc(q, d));
            DummyArrays.Fill(d, (byte)sbyte.MaxValue);
            DummyArrays.Fill(q, (byte)sbyte.MaxValue);
            AssertEquals(ScalarInt4DibitDotProduct(q, d), int4DibitDotProductFunc(q, d));
            DummyArrays.Fill(d, unchecked((byte)sbyte.MinValue));
            DummyArrays.Fill(q, unchecked((byte)sbyte.MinValue));
            AssertEquals(ScalarInt4DibitDotProduct(q, d), int4DibitDotProductFunc(q, d));
        }
    }

    // Independent reference: int4 query (4 bit-plane stripes) dot dibit doc (2 bit-plane stripes).
    // value = sum over query plane i and doc plane j of popcount(q_i AND d_j) << (i + j).
    internal static long ScalarInt4DibitDotProduct(byte[] q, byte[] d)
    {
        int stripeSize = d.Length / 2;
        long res = 0;
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                res += ((long)(DibitPopcount(q, i * stripeSize, d, j * stripeSize, stripeSize))) << (i + j);
            }
        }

        return res;
    }

    internal static int DibitPopcount(byte[] a, int aOffset, byte[] b, int bOffset, int length)
    {
        int res = 0;
        for (int k = 0; k < length; k++)
        {
            res += Integer.BitCount((a[aOffset + k] & b[bOffset + k]) & 0xFF);
        }

        return res;
    }

    public static int Popcount(byte[] a, int aOffset, byte[] b, int length)
    {
        int res = 0;
        for (int j = 0; j < length; j++)
        {
            int value = (a[aOffset + j] & b[j]) & 0xFF;
            for (int k = 0; k < (sizeof(byte) * 8); k++)
            {
                if ((value & (1 << k)) != 0)
                {
                    ++res;
                }
            }
        }

        return res;
    }

    public virtual void TestInt4Unpack()
    {
        // Cover lengths below, at, and above a vector register, plus odd lengths that force the
        // scalar tail of the vectorized implementation to run.
        foreach (int packedLen in new int[] { 0, 1, 2, 3, 7, 8, 15, 16, 17, 31, 32, 33, 63, 64, 2048 })
        {
            byte[] packed = new byte[packedLen];
            Random().NextBytes(packed);
            byte[] actual = new byte[packedLen * 2];
            VectorUtil.Int4Unpack(packed, actual);

            // reference: the original scalar loop this replaced
            byte[] expected = new byte[packedLen * 2];
            for (int i = 0; i < packedLen; i++)
            {
                expected[i] = (byte)((packed[i] >> 4) & 0x0F);
                expected[packedLen + i] = (byte)(packed[i] & 0x0F);
            }

            AssertArrayEquals("packedLen=" + packedLen, expected, actual);

            // every output nibble must be in [0,15]
            foreach (byte b in actual)
            {
                AssertTrue("value out of uint4 range: " + b, b >= 0 && b <= 15);
            }
        }
    }

    public virtual void TestInt4UnpackRejectsBadLength()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => VectorUtil.Int4Unpack(new byte[4], new byte[7]));
    }
}