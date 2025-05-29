using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
internal sealed class DefaultVectorUtilSupport : VectorUtilSupport
{
    internal DefaultVectorUtilSupport()
    {
    }

    // the way FMA should work! if available use it, otherwise fall back to mul/add
    [SuppressForbidden(reason: "Uses FMA only where fast and carefully contained")]
    private static float Fma(float a, float b, float c)
    {
        if (Constants.HAS_FAST_SCALAR_FMA)
        {
            return Math.Fma(a, b, c);
        }
        else
        {
            return a * b + c;
        }
    }

    public float DotProduct(float[] a, float[] b)
    {
        float res = 0F;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float acc1 = 0;
            float acc2 = 0;
            float acc3 = 0;
            float acc4 = 0;
            int upperBound = a.Length & ~(4 - 1);
            for (; i < upperBound; i += 4)
            {
                acc1 = Fma(a[i], b[i], acc1);
                acc2 = Fma(a[i + 1], b[i + 1], acc2);
                acc3 = Fma(a[i + 2], b[i + 2], acc3);
                acc4 = Fma(a[i + 3], b[i + 3], acc4);
            }

            res += acc1 + acc2 + acc3 + acc4;
        }

        for (; i < a.Length; i++)
        {
            res = Fma(a[i], b[i], res);
        }

        return res;
    }

    public float Cosine(float[] a, float[] b)
    {
        float sum = 0.0F;
        float norm1 = 0.0F;
        float norm2 = 0.0F;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float sum1 = 0;
            float sum2 = 0;
            float norm1_1 = 0;
            float norm1_2 = 0;
            float norm2_1 = 0;
            float norm2_2 = 0;
            int upperBound = a.Length & ~(2 - 1);
            for (; i < upperBound; i += 2)
            {
                // one
                sum1 = Fma(a[i], b[i], sum1);
                norm1_1 = Fma(a[i], a[i], norm1_1);
                norm2_1 = Fma(b[i], b[i], norm2_1);
                // two
                sum2 = Fma(a[i + 1], b[i + 1], sum2);
                norm1_2 = Fma(a[i + 1], a[i + 1], norm1_2);
                norm2_2 = Fma(b[i + 1], b[i + 1], norm2_2);
            }

            sum += sum1 + sum2;
            norm1 += norm1_1 + norm1_2;
            norm2 += norm2_1 + norm2_2;
        }

        for (; i < a.Length; i++)
        {
            sum = Fma(a[i], b[i], sum);
            norm1 = Fma(a[i], a[i], norm1);
            norm2 = Fma(b[i], b[i], norm2);
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    public float SquareDistance(float[] a, float[] b)
    {
        float res = 0;
        int i = 0;
        // if the array is big, unroll it
        if (a.Length > 32)
        {
            float acc1 = 0;
            float acc2 = 0;
            float acc3 = 0;
            float acc4 = 0;
            int upperBound = a.Length & ~(4 - 1);
            for (; i < upperBound; i += 4)
            {
                // one
                float diff1 = a[i] - b[i];
                acc1 = Fma(diff1, diff1, acc1);
                // two
                float diff2 = a[i + 1] - b[i + 1];
                acc2 = Fma(diff2, diff2, acc2);
                // three
                float diff3 = a[i + 2] - b[i + 2];
                acc3 = Fma(diff3, diff3, acc3);
                // four
                float diff4 = a[i + 3] - b[i + 3];
                acc4 = Fma(diff4, diff4, acc4);
            }

            res += acc1 + acc2 + acc3 + acc4;
        }

        for (; i < a.Length; i++)
        {
            float diff = a[i] - b[i];
            res = Fma(diff, diff, res);
        }

        return res;
    }

    public int DotProduct(byte[] a, byte[] b)
    {
        int total = 0;
        for (int i = 0; i < a.Length; i++)
        {
            total += a[i] * b[i];
        }

        return total;
    }

    public int Int4DotProduct(byte[] a, bool apacked, byte[] b, bool bpacked)
    {
        if (!((apacked && bpacked) == false))
            Debug.Fail("(apacked&&bpacked)==false");
        if (apacked || bpacked)
        {
            byte[] packed = apacked ? a : b;
            byte[] unpacked = apacked ? b : a;
            int total = 0;
            for (int i = 0; i < packed.Length; i++)
            {
                byte packedByte = packed[i];
                byte unpacked1 = unpacked[i];
                byte unpacked2 = unpacked[i + packed.Length];
                total += (packedByte & 0x0F) * unpacked2;
                total += ((packedByte & 0xFF) >> 4) * unpacked1;
            }

            return total;
        }

        return DotProduct(a, b);
    }

    public float Cosine(byte[] a, byte[] b)
    {
        // Note: this will not overflow if dim < 2^18, since max(byte * byte) = 2^14.
        int sum = 0;
        int norm1 = 0;
        int norm2 = 0;
        for (int i = 0; i < a.Length; i++)
        {
            byte elem1 = a[i];
            byte elem2 = b[i];
            sum += elem1 * elem2;
            norm1 += elem1 * elem1;
            norm2 += elem2 * elem2;
        }

        return (float)((sum / Math.Sqrt((double)(norm1) * (double)(norm2))));
    }

    public int SquareDistance(byte[] a, byte[] b)
    {
        // Note: this will not overflow if dim < 2^18, since max(byte * byte) = 2^14.
        int squareSum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int diff = a[i] - b[i];
            squareSum += diff * diff;
        }

        return squareSum;
    }
}