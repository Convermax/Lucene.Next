using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util;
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
        float[] v = new[]
        {
            1,
            0,
            0
        }, u = new[]
        {
            0,
            1
        };
        ExpectThrows(typeof(ArgumentException), (() => VectorUtil.DotProduct(u, v)));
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
        float[] v = new[]
        {
            1,
            0,
            0
        }, u = new[]
        {
            0,
            1
        };
        ExpectThrows(typeof(ArgumentException), (() => VectorUtil.SquareDistance(u, v)));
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
        float[] v = new[]
        {
            1,
            0,
            0
        }, u = new[]
        {
            0,
            1
        };
        ExpectThrows(typeof(ArgumentException), (() => VectorUtil.Cosine(u, v)));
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
        float[] v = new[]
        {
            0,
            0,
            0
        };
        ExpectThrows(typeof(ArgumentException), (() => VectorUtil.L2normalize(v)));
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

        foreach (VectorSimilarityFunction vectorSimilarityFunction in VectorSimilarityFunction.Values())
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
            l2 += v[i] * v[i];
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

    private static byte[] RandomVectorBytes()
    {
        BytesRef v = TestUtil.RandomBinaryTerm(Random(), TestUtil.NextInt(Random(), 1, 100));
        // clip at -127 to avoid overflow
        for (int i = v.offset; i < v.offset + v.length; i++)
        {
            if (v.bytes[i] == -128)
            {
                v.bytes[i] = -127;
            }
        }

        if (!(v.offset == 0))
            Debug.Fail("v.offset==0");
        return v.bytes;
    }

    public static byte[] RandomVectorBytes(int dim)
    {
        BytesRef v = TestUtil.RandomBinaryTerm(Random(), dim);
        // clip at -127 to avoid overflow
        for (int i = v.offset; i < v.offset + v.length; i++)
        {
            if (v.bytes[i] == -128)
            {
                v.bytes[i] = -127;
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
            -10,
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
            -128,
            -128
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
        AssertEquals(12, VectorUtil.SquareDistance(new byte[] { 1, 2, 3 }, new byte[] { -1, 0, 5 }), 0);
    }

    public virtual void TestRandomSquareDistanceBytes()
    {
        // the square distance of a vector with its inverse is equal to four times the sum of squares of
        // its components
        byte[] v = RandomVectorBytes();
        byte[] u = Negative(v);
        AssertEquals(4 * L2(v), VectorUtil.SquareDistance(u, v), DELTA);
    }

    public virtual void TestBasicCosineBytes()
    {
        AssertEquals(0.11952F, VectorUtil.Cosine(new byte[] { 1, 2, 3 }, new byte[] { -10, 0, 5 }), DELTA);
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

    public interface ToIntBiFunction
    {
        int Apply(byte[] a, byte[] b);
    }

    public virtual void TestBasicXorBitCount()
    {
        TestBasicXorBitCountImpl(VectorUtil.XorBitCount());
        TestBasicXorBitCountImpl(VectorUtil.XorBitCountInt());
        TestBasicXorBitCountImpl(VectorUtil.XorBitCountLong());
        // test sanity
        TestBasicXorBitCountImpl(TestVectorUtil.XorBitCount());
    }

    internal virtual void TestBasicXorBitCountImpl(ToIntBiFunction xorBitCount)
    {
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1 }, new byte[] { 1 }));
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 3 }));
        AssertEquals(1, xorBitCount.Apply(new byte[] { 1, 2, 3 }, new byte[] { 0, 2, 3 }));
        AssertEquals(2, xorBitCount.Apply(new byte[] { 1, 2, 3 }, new byte[] { 0, 6, 3 }));
        AssertEquals(3, xorBitCount.Apply(new byte[] { 1, 2, 3 }, new byte[] { 0, 6, 7 }));
        AssertEquals(4, xorBitCount.Apply(new byte[] { 1, 2, 3 }, new byte[] { 2, 6, 7 }));
        // 32-bit / int boundary
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1, 2, 3, 4 }, new byte[] { 1, 2, 3, 4 }));
        AssertEquals(1, xorBitCount.Apply(new byte[] { 1, 2, 3, 4 }, new byte[] { 0, 2, 3, 4 }));
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5 }, new byte[] { 1, 2, 3, 4, 5 }));
        AssertEquals(1, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5 }, new byte[] { 0, 2, 3, 4, 5 }));
        // 64-bit / long boundary
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
        AssertEquals(1, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new byte[] { 0, 2, 3, 4, 5, 6, 7, 8 }));
        AssertEquals(0, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
        AssertEquals(1, xorBitCount.Apply(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new byte[] { 0, 2, 3, 4, 5, 6, 7, 8, 9 }));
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
}