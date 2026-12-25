using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using Lucene.Internal.Vectorization;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Utilities for computations with numeric arrays, especially algebraic operations like vector dot
/// products. This class uses SIMD vectorization if the corresponding Java module is available and
/// enabled. To enable vectorized code, pass <c>--add-modules jdk.incubator.vector</c> to Java's
/// command line.
/// </para>
/// <para>
/// It will use CPU's <see href="https://en.wikipedia.org/wiki/Fused_multiply%E2%80%93add">FMA
/// instructions</see> if it is known to perform faster than separate multiply+add. This requires at
/// least Hotspot C2 enabled, which is the default for OpenJDK based JVMs.
/// </para>
/// <para>
/// To explicitly disable or enable FMA usage, pass the following system properties:
/// </para>
/// <list type="bullet">
/// <item><description><c>-Dlucene.useScalarFMA=(auto|true|false)</c> for scalar operations</description></item>
/// <item><description><c>-Dlucene.useVectorFMA=(auto|true|false)</c> for vectorized operations (with vector
///       incubator module)</description></item>
/// </list>
/// <para>
/// The default is <c>auto</c>, which enables this for known CPU types and JVM settings. If
/// Hotspot C2 is disabled, FMA and vectorization are <b>not</b> used.
/// </para>
/// <para>
/// Vectorization and FMA is only supported for Hotspot-based JVMs; it won't work on OpenJ9-based
/// JVMs unless they provide <c>com.sun.management.HotSpotDiagnosticMXBean</c>. Please also make
/// sure that you have the <c>jdk.management</c> module enabled in modularized applications.
/// </para>
/// </summary>
public sealed class VectorUtil
{
    public static readonly float EPSILON = 1E-4F;
    private static readonly IVectorUtilSupport IMPL = VectorizationProvider.GetInstance().GetVectorUtilSupport();
    private VectorUtil()
    {
    }

    /// <summary>
    /// Returns the vector dot product of the two vectors.
    /// </summary>
    /// <exception cref="ArgumentException">if the vectors' dimensions differ.</exception>
    public static float DotProduct(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.DotProduct(a, b);
        if (Asserts.Enabled && !float.IsFinite(r))
            throw new InvalidOperationException("not finite: " + r + " from <" + Arrays.ToString(a) + "," + Arrays.ToString(b) + ">");
        return r;
    }

    public static float DotProduct(short[] a, short[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float result = IMPL.DotProduct(a, b);
        if (Asserts.Enabled && !float.IsFinite(result))
            throw new InvalidOperationException("not finite: " + JavaText.Format(result) + " from <" + Arrays.ToString(a) + "," + Arrays.ToString(b) + ">");
        return result;
    }

    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    /// <exception cref="ArgumentException">if the vectors' dimensions differ.</exception>
    public static float Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.Cosine(a, b);
        if (Asserts.Enabled && !float.IsFinite(r))
            throw new InvalidOperationException("Float.IsFinite(r)");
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
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    public static float Cosine(short[] a, short[] b)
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
    /// <exception cref="ArgumentException">if the vectors' dimensions differ.</exception>
    public static float SquareDistance(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float r = IMPL.SquareDistance(a, b);
        if (Asserts.Enabled && !float.IsFinite(r))
            throw new InvalidOperationException("Float.IsFinite(r)");
        return r;
    }

    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    /// <exception cref="ArgumentException">if the vectors' dimensions differ.</exception>
    public static float SquareDistance(short[] a, short[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        float result = IMPL.SquareDistance(a, b);
        if (Asserts.Enabled && !float.IsFinite(result))
            throw new InvalidOperationException("float.IsFinite(result)");
        return result;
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
    /// Returns the sum of squared differences between two uint4 (values between [0,15]) vectors.
    /// </summary>
    public static int Int4SquareDistance(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Int4SquareDistance(a, b);
    }

    /// <summary>
    /// Returns the sum of squared differences between two uint4 (values between [0,15]) vectors. The
    /// second vector is considered "packed" (i.e. every byte representing two values).
    /// </summary>
    public static int Int4SquareDistanceSinglePacked(byte[] unpacked, byte[] packed)
    {
        if (packed.Length != ((unpacked.Length + 1) >> 1))
        {
            throw new ArgumentException("vector dimensions differ: " + unpacked.Length + "!= 2 * " + packed.Length);
        }

        return IMPL.Int4SquareDistanceSinglePacked(unpacked, packed);
    }

    /// <summary>
    /// Returns the sum of squared differences between two uint4 (values between [0,15]) vectors. Both
    /// vectors are considered "packed" (i.e. every byte representing two values).
    /// </summary>
    public static int Int4SquareDistanceBothPacked(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Int4SquareDistanceBothPacked(a, b);
    }

    /// <summary>
    /// Returns the sum of squared differences of the two vectors where each byte is unsigned
    /// </summary>
    public static int Uint8SquareDistance(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Uint8SquareDistance(a, b);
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
        double squaredNorm = IMPL.DotProduct(v, v);
        return IsUnitVector(squaredNorm);
    }

    public static bool IsUnitVector(double squaredNorm)
    {
        return Math.Abs(squaredNorm - 1.0D) <= EPSILON;
    }

    /// <summary>
    /// Modifies the argument to be unit length, dividing by its l2-norm.
    /// </summary>
    /// <param name="v">the vector to normalize</param>
    /// <param name="throwOnZero">whether to throw an exception when <c>v</c> has all zeros</param>
    /// <returns>the input array after normalization</returns>
    /// <exception cref="ArgumentException">when the vector is all zero and throwOnZero is true</exception>
    public static float[] L2normalize(float[] v, bool throwOnZero)
    {
        return IMPL.L2normalize(v, throwOnZero);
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

    /// <summary>
    /// Dot product over bytes assuming that the values are actually unsigned.
    /// </summary>
    /// <param name = "a">uint8 byte vector</param>
    /// <param name = "b">another uint8 byte vector of the same dimension</param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int Uint8DotProduct(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Uint8DotProduct(a, b);
    }

    /// <summary>
    /// Dot product computed over uint4 (values between [0,15]) bytes.
    /// </summary>
    /// <param name = "a">bytes containing a vector</param>
    /// <param name = "b">bytes containing another vector, of the same dimension</param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int Int4DotProduct(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + "!=" + b.Length);
        }

        return IMPL.Int4DotProduct(a, b);
    }

    /// <summary>
    /// Dot product computed over uint4 (values between [0,15]) bytes. The second vector is considered
    /// "packed" (i.e. every byte representing two values). The following packing is assumed:
    ///
    /// <code>
    ///   packed[0] = (raw[0] * 16) | raw[packed.length];
    ///   packed[1] = (raw[1] * 16) | raw[packed.length + 1];
    ///   ...
    ///   packed[packed.length - 1] = (raw[packed.length - 1] * 16) | raw[2 * packed.length - 1];
    /// </code>
    /// </summary>
    /// <param name="unpacked">the unpacked vector, of even length</param>
    /// <param name="packed">the packed vector, of length <c>(unpacked.length + 1) / 2</c></param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int Int4DotProductSinglePacked(byte[] unpacked, byte[] packed)
    {
        if (packed.Length != ((unpacked.Length + 1) >> 1))
        {
            throw new ArgumentException("vector dimensions differ: " + unpacked.Length + " != 2 * " + packed.Length);
        }

        return IMPL.Int4DotProductSinglePacked(unpacked, packed);
    }

    /// <summary>
    /// Unpacks uint4 nibbles: the high nibble of <c>packed[i]</c> goes to <c>unpacked[i]</c>, the
    /// low nibble to <c>unpacked[packed.length + i]</c>.
    /// </summary>
    public static void Int4Unpack(byte[] packed, byte[] unpacked)
    {
        if (unpacked.Length != packed.Length * 2)
        {
            throw new ArgumentException("vector dimensions differ: " + unpacked.Length + " != 2 * " + packed.Length);
        }

        IMPL.Int4Unpack(packed, unpacked);
    }

    /// <summary>
    /// Dot product computed over uint4 (values between [0,15]) bytes. Both vectors are considered
    /// "packed" (i.e. every byte representing two values).
    /// </summary>
    /// <param name = "a">bytes containing a packed vector</param>
    /// <param name = "b">bytes containing another packed vector, of the same dimension</param>
    /// <returns>the value of the dot product of the two vectors</returns>
    public static int Int4DotProductBothPacked(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            throw new ArgumentException("vector dimensions differ: " + a.Length + " != " + b.Length);
        }

        return IMPL.Int4DotProductBothPacked(a, b);
    }

    /// <summary>
    /// Dot product computed over int4 (values between [0,15]) bytes and a binary vector.
    /// </summary>
    /// <param name = "q">the int4 query vector</param>
    /// <param name = "d">the binary document vector</param>
    /// <returns>the dot product</returns>
    public static long Int4BitDotProduct(byte[] q, byte[] d)
    {
        if (q.Length != d.Length * 4)
        {
            throw new ArgumentException("vector dimensions incompatible: " + q.Length + "!= " + 4 + " x " + d.Length);
        }

        return IMPL.Int4BitDotProduct(q, d);
    }

    /// <summary>
    /// <para>
    /// Dot product computed over int4 (values between [0,15]) bytes and a dibit (2-bit) vector.
    /// </para>
    /// <para>
    /// The int4 query vector is expected to be transposed (4 stripes, each containing one bit plane
    /// of all dimensions). The dibit document vector is expected to be transposed (2 stripes: lower
    /// bits first, then upper bits).
    /// </para>
    /// </summary>
    /// <param name="q">the int4 query vector (transposed, 4 stripes)</param>
    /// <param name="d">the dibit document vector (transposed, 2 stripes)</param>
    /// <returns>the dot product</returns>
    public static long Int4DibitDotProduct(byte[] q, byte[] d)
    {
        if (q.Length != d.Length * 2)
        {
            throw new ArgumentException("vector dimensions incompatible: " + q.Length + "!= " + 2 + " x " + d.Length);
        }

        return IMPL.Int4DibitDotProduct(q, d);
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
        if (a.Length >= 64 && (Avx2.IsSupported || AdvSimd.IsSupported))
        {
            return XorBitCountSimd(a, b);
        }

        int distance = 0;
        var va = MemoryMarshal.Cast<byte, uint>(a.AsSpan());
        var vb = MemoryMarshal.Cast<byte, uint>(b.AsSpan());
        for (int i = 0; i < va.Length; i++)
        {
            distance += BitOperations.PopCount(va[i] ^ vb[i]);
        }

        for (int i = va.Length * sizeof(uint); i < a.Length; i++)
        {
            distance += BitOperations.PopCount((uint)(a[i] ^ b[i]));
        }

        return distance;
    }

    /// <summary>
    /// XOR bit count striding over 8 bytes at a time.
    /// </summary>
    internal static int XorBitCountLong(byte[] a, byte[] b)
    {
        if (a.Length >= 64 && (Avx2.IsSupported || AdvSimd.IsSupported))
        {
            return XorBitCountSimd(a, b);
        }

        int distance = 0;
        var va = MemoryMarshal.Cast<byte, ulong>(a.AsSpan());
        var vb = MemoryMarshal.Cast<byte, ulong>(b.AsSpan());
        for (int i = 0; i < va.Length; i++)
        {
            distance += BitOperations.PopCount(va[i] ^ vb[i]);
        }

        for (int i = va.Length * sizeof(ulong); i < a.Length; i++)
        {
            distance += BitOperations.PopCount((uint)(a[i] ^ b[i]));
        }

        return distance;
    }

    private static int XorBitCountSimd(byte[] a, byte[] b)
    {
        int distance = 0;
        int i = 0;
        if (Avx2.IsSupported && a.Length >= Vector256<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector256<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector256<byte>>(b.AsSpan());
            var lut = Vector256.Create(
                (byte)0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 4,
                0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 4);
            var mask0F = Vector256.Create((byte)0x0F);
            var zero = Vector256<byte>.Zero;
            var sum = Vector256<ulong>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 31, va.Length);
                var acc = zero;
                for (; i < end; i++)
                {
                    var x = va[i] ^ vb[i];
                    acc += Avx2.Shuffle(lut, x & mask0F) + Avx2.Shuffle(lut, (x.AsUInt16() >>> 4).AsByte() & mask0F);
                }

                sum += Avx2.SumAbsoluteDifferences(acc, zero).AsUInt64();
            }

            distance = (int)Vector256.Sum(sum);
            i *= Vector256<byte>.Count;
        }
        else if (AdvSimd.IsSupported && a.Length >= Vector128<byte>.Count)
        {
            var va = MemoryMarshal.Cast<byte, Vector128<byte>>(a.AsSpan());
            var vb = MemoryMarshal.Cast<byte, Vector128<byte>>(b.AsSpan());
            var sum = Vector128<ulong>.Zero;
            while (i < va.Length)
            {
                int end = Math.Min(i + 31, va.Length);
                var acc = Vector128<byte>.Zero;
                for (; i < end; i++)
                {
                    acc += AdvSimd.PopCount(va[i] ^ vb[i]);
                }

                sum += AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(AdvSimd.AddPairwiseWidening(acc)));
            }

            distance = (int)Vector128.Sum(sum);
            i *= Vector128<byte>.Count;
        }

        if (a.Length - i >= sizeof(ulong))
        {
            var ua = MemoryMarshal.Cast<byte, ulong>(a.AsSpan(i));
            var ub = MemoryMarshal.Cast<byte, ulong>(b.AsSpan(i));
            for (int k = 0; k < ua.Length; k++)
            {
                distance += BitOperations.PopCount(ua[k] ^ ub[k]);
            }

            i += ua.Length * sizeof(ulong);
        }

        for (; i < a.Length; i++)
        {
            distance += BitOperations.PopCount((uint)(a[i] ^ b[i]));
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
        float denom = (float)(a.Length * (1 << 15));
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
    /// <para>
    /// Converts a dot product or cosine similarity value to a normalized score in the [0, 1] range.
    /// </para>
    /// <para>
    /// This transformation is necessary when consistent non-negative scores are required. It maps
    /// input values from [-1, 1] to [0, 1] using the formula: (1 + value) / 2. Any result below 0 is
    /// clamped to 0 for numerical safety.
    /// </para>
    /// </summary>
    /// <param name="value">the similarity value (dot product or cosine), typically in the range [-1, 1]</param>
    /// <returns>a normalized score between 0 and 1</returns>
    public static float NormalizeToUnitInterval(float value)
    {
        return Math.Max((1 + value) / 2, 0);
    }

    /// <summary>
    /// <para>
    /// Maps a non-negative squared distance to a similarity score in the range (0, 1].
    /// </para>
    /// <para>
    /// Uses the transformation: <c>similarity = 1 / (1 + squaredDistance)</c>. Smaller distances
    /// yield scores closer to 1; larger distances approach 0.
    /// </para>
    /// </summary>
    /// <param name="squaredDistance">squared Euclidean distance (must be ≥ 0)</param>
    /// <returns>similarity score in (0, 1]</returns>
    public static float NormalizeDistanceToUnitInterval(float squaredDistance)
    {
        return 1.0F / (1.0F + squaredDistance);
    }

    /// <summary>
    /// Checks if a float vector only has finite components.
    /// </summary>
    /// <param name="v">bytes containing a vector</param>
    /// <returns>the vector for call-chaining</returns>
    /// <exception cref="ArgumentException">if any component of vector is not finite</exception>
    public static float[] CheckFinite(float[] v)
    {
        for (int i = 0; i < v.Length; i++)
        {
            if (!float.IsFinite(v[i]))
            {
                throw new ArgumentException("non-finite value at vector[" + i + "]=" + v[i]);
            }
        }

        return v;
    }

    /// <summary>
    /// Checks if a float16 vector, encoded as <c>short[]</c>, only has finite components. A float16
    /// value is non-finite (i.e. an infinity or NaN) when all five exponent bits are set, which is
    /// detected by <c>(v[i] &amp; 0x7C00) == 0x7C00</c>. This bitmask check is used instead of <c>Float.isFinite(Float.float16ToFloat(v[i]))</c> because it avoids a per-element half-to-single
    /// precision conversion and is measurably faster.
    /// </summary>
    /// <param name="v">shorts containing a float16 vector</param>
    /// <returns>the vector for call-chaining</returns>
    /// <exception cref="ArgumentException">if any component of the vector is not finite</exception>
    public static short[] CheckFiniteFloat16(short[] v)
    {
        for (int i = 0; i < v.Length; i++)
        {
            if ((v[i] & 0x7C00) == 0x7C00)
            {
                throw new ArgumentException("non-finite float16 value at vector[" + i + "]=" + FloatUtils.Float16ToFloat(v[i]));
            }
        }

        return v;
    }

    /// <summary>
    /// Returns true if all dimensions of provided vector are zero, false otherwise.
    /// </summary>
    public static bool IsZeroVector(float[] v)
    {
        foreach (float value in v)
        {
            if (value != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns true if all dimensions of provided float16 vector, encoded as <c>short[]</c>, are zero
    /// (either <c>+0</c> or <c>-0</c>), false otherwise.
    /// </summary>
    public static bool IsZeroVectorFloat16(short[] v)
    {
        foreach (short value in v)
        {
            if ((value & 0x7FFF) != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns true if all dimensions of provided vector are zero, false otherwise.
    /// </summary>
    public static bool IsZeroVector(byte[] v)
    {
        foreach (byte value in v)
        {
            if (value != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Given an array <c>buffer</c> that is sorted between indexes <c>0</c> inclusive and <c>to</c>
    /// exclusive, find the first array index whose value is greater than or equal to <c>target</c>.
    /// This index is guaranteed to be at least <c>from</c>. If there is no such array index, <c>to</c> is returned.
    /// </summary>
    public static int FindNextGEQ(int[] buffer, int target, int from, int to)
    {
        for (int i = 0; Asserts.Enabled && i < to - 1; i++)
        {
            if (buffer[i] > buffer[i + 1])
                throw new InvalidOperationException("buffer[i]<=buffer[i+1]");
        }

        return IMPL.FindNextGEQ(buffer, target, from, to);
    }

    /// <summary>
    /// Scalar quantizes <c>vector</c>, putting the result into <c>dest</c>.
    /// </summary>
    /// <param name="vector">the vector to quantize</param>
    /// <param name="dest">the destination vector</param>
    /// <param name="scale">the scaling factor</param>
    /// <param name="alpha">the alpha value</param>
    /// <param name="minQuantile">the lower quantile of the distribution</param>
    /// <param name="maxQuantile">the upper quantile of the distribution</param>
    /// <returns>the corrective offset that needs to be applied to the score</returns>
    public static float MinMaxScalarQuantize(float[] vector, byte[] dest, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        if (vector.Length != dest.Length)
            throw new ArgumentException("source and destination arrays should be the same size");
        return IMPL.MinMaxScalarQuantize(vector, dest, scale, alpha, minQuantile, maxQuantile);
    }

    /// <summary>
    /// Recalculates the offset for <c>vector</c>.
    /// </summary>
    /// <param name="vector">the vector to quantize</param>
    /// <param name="oldAlpha">the previous alpha value</param>
    /// <param name="oldMinQuantile">the previous lower quantile</param>
    /// <param name="scale">the scaling factor</param>
    /// <param name="alpha">the alpha value</param>
    /// <param name="minQuantile">the lower quantile of the distribution</param>
    /// <param name="maxQuantile">the upper quantile of the distribution</param>
    /// <returns>the new corrective offset</returns>
    public static float RecalculateOffset(byte[] vector, float oldAlpha, float oldMinQuantile, float scale, float alpha, float minQuantile, float maxQuantile)
    {
        return IMPL.RecalculateScalarQuantizationOffset(vector, oldAlpha, oldMinQuantile, scale, alpha, minQuantile, maxQuantile);
    }

    /// <summary>
    /// filter both <c>docBuffer</c> and <c>scoreBuffer</c> with <c>minScoreInclusive</c>, each
    /// <c>docBuffer</c> and <c>scoreBuffer</c> of the same index forms a pair, pairs with score not
    /// greater than or equal to <c>minScoreInclusive</c> will be filtered out from the array.
    /// </summary>
    /// <param name="docBuffer">doc buffer contains docs (or some other value forms a pair with <c>scoreBuffer</c>)</param>
    /// <param name="scoreBuffer">score buffer contains scores to be compared with <c>minScoreInclusive</c></param>
    /// <param name="minScoreInclusive">minimal required score to not be filtered out</param>
    /// <param name="upTo">where the filter should end</param>
    /// <returns>how many pairs left after filter</returns>
    public static int FilterByScore(int[] docBuffer, double[] scoreBuffer, double minScoreInclusive, int upTo)
    {
        if (docBuffer.Length != scoreBuffer.Length || docBuffer.Length < upTo)
        {
            throw new ArgumentException("docBuffer and scoreBuffer should keep same length and at least as long as upTo");
        }

        return IMPL.FilterByScore(docBuffer, scoreBuffer, minScoreInclusive, upTo);
    }

    /// <summary>
    /// Expands 64 integers in-place into a 256-element array by extracting individual bytes. Each
    /// 32-bit integer is split into 4 bytes. Only works on arrays with 256 length.
    /// </summary>
    /// <param name = "arr">the array to expand in-place</param>
    public static void Expand8(int[] arr)
    {
        IMPL.Expand8(arr);
    }
}
