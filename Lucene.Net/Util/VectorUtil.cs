using Org.Apache.Lucene.Internal.Vectorization;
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
public sealed class VectorUtil
{
    private static readonly float EPSILON = 1E-4F;
    private static readonly VectorUtilSupport IMPL = VectorizationProvider.GetInstance().GetVectorUtilSupport();
    private VectorUtil()
    {
    }

    /// <summary>
    /// Returns the vector dot product of the two vectors.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the vectors' dimensions differ.</exception>
    public static float DotProduct(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.DotProduct(a, b);
        if (!(Float.IsFinite(r)))
            Debug.Fail("Float.IsFinite(r)");
        return r;
    }

    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the vectors' dimensions differ.</exception>
    public static float Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.Cosine(a, b);
        if (!(Float.IsFinite(r)))
            Debug.Fail("Float.IsFinite(r)");
        return r;
    }

    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    public static float Cosine(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Cosine(a, b);
    }

    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the vectors' dimensions differ.</exception>
    public static float SquareDistance(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.SquareDistance(a, b);
        if (!(Float.IsFinite(r)))
            Debug.Fail("Float.IsFinite(r)");
        return r;
    }

    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    public static int SquareDistance(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.SquareDistance(a, b);
    }

    /// <summary>
    /// Modifies the argument to be unit length, dividing by its l2-norm. IllegalArgumentException is
    /// thrown for zero vectors.
    /// </summary>
    /// <returns>the input array after normalization</returns>
    public static float[] L2normalize(float[] v)
    {
        L2normalize(v, true);
        return v;
    }

    public static bool IsUnitVector(float[] v)
    {
        double l1norm = IMPL.DotProduct(v, v);
        return Math.Abs(l1norm - 1.0D) <= EPSILON;
    }

    /// <summary>
    /// Modifies the argument to be unit length, dividing by its l2-norm.
    /// </summary>
    /// <param name = "v">the vector to normalize</param>
    /// <param name = "throwOnZero">whether to throw an exception when <code>v</code> has all zeros</param>
    /// <returns>the input array after normalization</returns>
    /// <exception cref = "IllegalArgumentException">when the vector is all zero and throwOnZero is true</exception>
    public static float[] L2normalize(float[] v, bool throwOnZero)
    {
        double l1norm = IMPL.DotProduct(v, v);
        if (l1norm == 0)
        {
            if (throwOnZero)
            {
                throw new ArgumentException("Cannot normalize a zero-length vector");
            }
            else
            {
                return v;
            }
        }

        if (Math.Abs(l1norm - 1.0D) <= EPSILON)
        {
            return v;
        }

        int dim = v.Length;
        double l2norm = Math.Sqrt(l1norm);
        for (int i = 0; i < dim; i++)
        {
            v[i] /= (float)(l2norm);
        }

        return v;
    }

    /// <summary>
    /// Adds the second argument to the first
    /// </summary>
    /// <param name = "u">the destination</param>
    /// <param name = "v">the vector to add to the destination</param>
    public static void Add(float[] u, float[] v)
    {
        for (int i = 0; i < u.Length; i++)
        {
            u[i] += v[i];
        }
    }

    /// <summary>
    /// Dot product computed over signed bytes.
    /// </summary>
    /// <param name = "a">bytes containing a vector</param>
    /// <param name = "b">bytes containing another vector, of the same dimension</param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int DotProduct(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.DotProduct(a, b);
    }

    public static int Int4DotProduct(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Int4DotProduct(a, false, b, false);
    }

    /// <summary>
    /// Dot product computed over int4 (values between [0,15]) bytes. The second vector is considered
    /// "packed" (i.e. every byte representing two values). The following packing is assumed:
    /// 
    /// <pre class="prettyprint lang-java">
    ///   packed[0] = (raw[0] * 16) | raw[packed.length];
    ///   packed[1] = (raw[1] * 16) | raw[packed.length + 1];
    ///   ...
    ///   packed[packed.length - 1] = (raw[packed.length - 1] * 16) | raw[2 * packed.length - 1];
    /// </pre>
    /// </summary>
    /// <param name = "unpacked">the unpacked vector, of even length</param>
    /// <param name = "packed">the packed vector, of length {@code (unpacked.length + 1) / 2}</param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int Int4DotProductPacked(byte[] unpacked, byte[] packed)
    {
        if (packed.Length != ((unpacked.Length + 1) >> 1))
        {
            throw new ArgumentException("vector dimensions differ: " + unpacked.Length + "!= 2 * " + packed.Length);
        }

        return IMPL.Int4DotProduct(unpacked, false, packed, true);
    }

    /// <summary>
    /// For xorBitCount we stride over the values as either 64-bits (long) or 32-bits (int) at a time.
    /// On ARM Long::bitCount is not vectorized, and therefore produces less than optimal code, when
    /// compared to Integer::bitCount. While Long::bitCount is optimal on x64. See
    /// https://bugs.openjdk.org/browse/JDK-8336000
    /// </summary>
    internal static readonly bool XOR_BIT_COUNT_STRIDE_AS_INT = Constants.OS_ARCH.Equals("aarch64");
    /// <summary>
    /// XOR bit count computed over signed bytes.
    /// </summary>
    /// <param name = "a">bytes containing a vector</param>
    /// <param name = "b">bytes containing another vector, of the same dimension</param>
    /// <returns>the value of the XOR bit count of the two vectors</returns>
    public static int XorBitCount(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        if (XOR_BIT_COUNT_STRIDE_AS_INT)
        {
            return XorBitCountInt(a, b);
        }
        else
        {
            return XorBitCountLong(a, b);
        }
    }

    /// <summary>
    /// XOR bit count striding over 4 bytes at a time.
    /// </summary>
    internal static int XorBitCountInt(byte[] a, byte[] b)
    {
        int distance = 0, i = 0;
        for (int upperBound = a.Length & -sizeof(int); i < upperBound; i += sizeof(int))
        {
            distance += Integer.BitCount((int)(BitUtil.VH_NATIVE_INT.Get(a, i)) ^ (int)(BitUtil.VH_NATIVE_INT.Get(b, i)));
        }

        // tail:
        for (; i < a.Length; i++)
        {
            distance += Integer.BitCount((a[i] ^ b[i]) & 0xFF);
        }

        return distance;
    }

    /// <summary>
    /// XOR bit count striding over 8 bytes at a time.
    /// </summary>
    internal static int XorBitCountLong(byte[] a, byte[] b)
    {
        int distance = 0, i = 0;
        for (int upperBound = a.Length & -sizeof(long) ; i < upperBound; i += sizeof(long) )
        {
            distance += Long.BitCount((long)(BitUtil.VH_NATIVE_LONG.Get(a, i)) ^ (long)(BitUtil.VH_NATIVE_LONG.Get(b, i)));
        }

        // tail:
        for (; i < a.Length; i++)
        {
            distance += Integer.BitCount((a[i] ^ b[i]) & 0xFF);
        }

        return distance;
    }

    /// <summary>
    /// Dot product score computed over signed bytes, scaled to be in [0, 1].
    /// </summary>
    /// <param name = "a">bytes containing a vector</param>
    /// <param name = "b">bytes containing another vector, of the same dimension</param>
    /// <returns>the value of the similarity function applied to the two vectors</returns>
    public static float DotProductScore(byte[] a, byte[] b)
    {
        // divide by 2 * 2^14 (maximum absolute value of product of 2 signed bytes) * len
        float denom = (float)((a.Length * (1 << 15)));
        return 0.5F + DotProduct(a, b) / denom;
    }

    /// <summary>
    /// </summary>
    /// <param name = "vectorDotProductSimilarity">the raw similarity between two vectors</param>
    /// <returns>A scaled score preventing negative scores for maximum-inner-product</returns>
    public static float ScaleMaxInnerProductScore(float vectorDotProductSimilarity)
    {
        if (vectorDotProductSimilarity < 0)
        {
            return 1 / (1 + -1 * vectorDotProductSimilarity);
        }

        return vectorDotProductSimilarity + 1;
    }

    /// <summary>
    /// Checks if a float vector only has finite components.
    /// </summary>
    /// <param name = "v">bytes containing a vector</param>
    /// <returns>the vector for call-chaining</returns>
    /// <exception cref = "IllegalArgumentException">if any component of vector is not finite</exception>
    public static float[] CheckFinite(float[] v)
    {
        for (int i = 0; i < v.Length; i++)
        {
            if (!Float.IsFinite(v[i]))
            {
                throw new ArgumentException("non-finite value at vector[" + i + "]=" + v[i]);
            }
        }

        return v;
    }
}