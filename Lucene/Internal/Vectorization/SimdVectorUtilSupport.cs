using System.Numerics;
using System.Runtime.InteropServices;
using Lucene.Util;

namespace Lucene.Internal.Vectorization;

/// <summary>
/// The .NET counterpart of the Panama implementation: float vectors use <see cref="Vector{T}"/>,
/// byte vectors use the scalar code.
/// </summary>
internal sealed class SimdVectorUtilSupport : VectorUtilSupport
{
    private readonly DefaultVectorUtilSupport scalar = new DefaultVectorUtilSupport();

    public float DotProduct(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var acc1 = Vector<float>.Zero;
        var acc2 = Vector<float>.Zero;
        var acc3 = Vector<float>.Zero;
        var acc4 = Vector<float>.Zero;
        int i = 0;
        for (; i + 4 <= va.Length; i += 4)
        {
            acc1 = Vector.MultiplyAddEstimate(va[i], vb[i], acc1);
            acc2 = Vector.MultiplyAddEstimate(va[i + 1], vb[i + 1], acc2);
            acc3 = Vector.MultiplyAddEstimate(va[i + 2], vb[i + 2], acc3);
            acc4 = Vector.MultiplyAddEstimate(va[i + 3], vb[i + 3], acc4);
        }

        for (; i < va.Length; i++)
        {
            acc1 = Vector.MultiplyAddEstimate(va[i], vb[i], acc1);
        }

        float res = Vector.Sum(acc1 + acc2 + (acc3 + acc4));
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            res += a[j] * b[j];
        }

        return res;
    }

    public float Cosine(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var sum1 = Vector<float>.Zero;
        var sum2 = Vector<float>.Zero;
        var norm1_1 = Vector<float>.Zero;
        var norm1_2 = Vector<float>.Zero;
        var norm2_1 = Vector<float>.Zero;
        var norm2_2 = Vector<float>.Zero;
        int i = 0;
        for (; i + 2 <= va.Length; i += 2)
        {
            var x1 = va[i];
            var y1 = vb[i];
            sum1 = Vector.MultiplyAddEstimate(x1, y1, sum1);
            norm1_1 = Vector.MultiplyAddEstimate(x1, x1, norm1_1);
            norm2_1 = Vector.MultiplyAddEstimate(y1, y1, norm2_1);
            var x2 = va[i + 1];
            var y2 = vb[i + 1];
            sum2 = Vector.MultiplyAddEstimate(x2, y2, sum2);
            norm1_2 = Vector.MultiplyAddEstimate(x2, x2, norm1_2);
            norm2_2 = Vector.MultiplyAddEstimate(y2, y2, norm2_2);
        }

        if (i < va.Length)
        {
            var x = va[i];
            var y = vb[i];
            sum1 = Vector.MultiplyAddEstimate(x, y, sum1);
            norm1_1 = Vector.MultiplyAddEstimate(x, x, norm1_1);
            norm2_1 = Vector.MultiplyAddEstimate(y, y, norm2_1);
        }

        float sum = Vector.Sum(sum1 + sum2);
        float norm1 = Vector.Sum(norm1_1 + norm1_2);
        float norm2 = Vector.Sum(norm2_1 + norm2_2);
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            sum += a[j] * b[j];
            norm1 += a[j] * a[j];
            norm2 += b[j] * b[j];
        }

        return (float)(sum / Math.Sqrt((double)norm1 * (double)norm2));
    }

    public float SquareDistance(float[] a, float[] b)
    {
        var va = MemoryMarshal.Cast<float, Vector<float>>(a.AsSpan());
        var vb = MemoryMarshal.Cast<float, Vector<float>>(b.AsSpan());
        var acc1 = Vector<float>.Zero;
        var acc2 = Vector<float>.Zero;
        var acc3 = Vector<float>.Zero;
        var acc4 = Vector<float>.Zero;
        int i = 0;
        for (; i + 4 <= va.Length; i += 4)
        {
            var diff1 = va[i] - vb[i];
            acc1 = Vector.MultiplyAddEstimate(diff1, diff1, acc1);
            var diff2 = va[i + 1] - vb[i + 1];
            acc2 = Vector.MultiplyAddEstimate(diff2, diff2, acc2);
            var diff3 = va[i + 2] - vb[i + 2];
            acc3 = Vector.MultiplyAddEstimate(diff3, diff3, acc3);
            var diff4 = va[i + 3] - vb[i + 3];
            acc4 = Vector.MultiplyAddEstimate(diff4, diff4, acc4);
        }

        for (; i < va.Length; i++)
        {
            var diff = va[i] - vb[i];
            acc1 = Vector.MultiplyAddEstimate(diff, diff, acc1);
        }

        float res = Vector.Sum(acc1 + acc2 + (acc3 + acc4));
        for (int j = va.Length * Vector<float>.Count; j < a.Length; j++)
        {
            float diff = a[j] - b[j];
            res += diff * diff;
        }

        return res;
    }

    // float16 (short[]) operations delegate to scalar implementation, as in Java
    public float DotProduct(short[] a, short[] b)
    {
        return scalar.DotProduct(a, b);
    }

    public float Cosine(short[] a, short[] b)
    {
        return scalar.Cosine(a, b);
    }

    public float SquareDistance(short[] a, short[] b)
    {
        return scalar.SquareDistance(a, b);
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        return scalar.DotProduct(a, b);
    }

    public int Uint8DotProduct(byte[] a, byte[] b)
    {
        return scalar.Uint8DotProduct(a, b);
    }

    public int Int4DotProduct(byte[] a, byte[] b)
    {
        return scalar.Int4DotProduct(a, b);
    }

    public int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        return scalar.Int4DotProductSinglePacked(unpacked, packed);
    }

    public int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        return scalar.Int4DotProductBothPacked(a, b);
    }

    public int Int4SquareDistance(byte[] a, byte[] b)
    {
        return scalar.Int4SquareDistance(a, b);
    }

    public int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        return scalar.Int4SquareDistanceSinglePacked(unpacked, packed);
    }

    public int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        return scalar.Int4SquareDistanceBothPacked(a, b);
    }

    public int Uint8SquareDistance(byte[] a, byte[] b)
    {
        return scalar.Uint8SquareDistance(a, b);
    }

    public int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        return scalar.FindNextGEQ(buffer, target, from, to);
    }

    public long Int4BitDotProduct(byte[] int4Quantized, byte[] binaryQuantized)
    {
        return scalar.Int4BitDotProduct(int4Quantized, binaryQuantized);
    }

    public long Int4DibitDotProduct(byte[] int4Quantized, byte[] dibitQuantized)
    {
        return scalar.Int4DibitDotProduct(int4Quantized, dibitQuantized);
    }

    public float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return scalar.MinMaxScalarQuantize(vector, dest, scale, alpha, minQuantile, maxQuantile);
    }

    public float RecalculateScalarQuantizationOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return scalar.RecalculateScalarQuantizationOffset(vector, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    public int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        return scalar.FilterByScore(docBuffer, scoreBuffer, minScoreInclusive, upTo);
    }

    // not the scalar code: its dot product rounds differently, so that a vector at the edge of the
    // tolerance would be left alone here and still fail VectorUtil.isUnitVector
    public float[] L2normalize(float[] v, bool throwOnZero)
    {
        double squaredNorm = this.DotProduct(v, v);
        if (squaredNorm == 0)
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

        if (VectorUtil.IsUnitVector(squaredNorm))
        {
            return v;
        }

        float invNorm = 1.0F / (float)Math.Sqrt(squaredNorm);
        var vectors = MemoryMarshal.Cast<float, Vector<float>>(v.AsSpan());
        for (int i = 0; i < vectors.Length; i++)
        {
            vectors[i] *= invNorm;
        }

        for (int i = vectors.Length * Vector<float>.Count; i < v.Length; i++)
        {
            v[i] *= invNorm;
        }

        return v;
    }

    public void Expand8(int[] arr)
    {
        scalar.Expand8(arr);
    }

    public float Cosine(byte[] a, byte[] b)
    {
        return scalar.Cosine(a, b);
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        return scalar.SquareDistance(a, b);
    }

    public void Int4Unpack(byte[] packed, byte[] unpacked)
    {
        scalar.Int4Unpack(packed, unpacked);
    }
}
