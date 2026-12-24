namespace Lucene.Internal.Hppc;

/// <summary>
/// <para>
/// Bit mixing utilities. The purpose of these methods is to evenly distribute key space over int32
/// range.
/// </para>
/// <para>
/// Forked from com.carrotsearch.hppc.BitMixer
/// </para>
/// <para>
/// github: https://github.com/carrotsearch/hppc release: 0.10.0
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class BitMixer
{
    // Don't bother mixing very small key domains much.
    public static int Mix(byte key)
    {
        return key * PHI_C32;
    }

    public static int Mix(short key)
    {
        return MixPhi(key);
    }

    public static int Mix(char key)
    {
        return MixPhi(key);
    }

    // Better mix for larger key domains.
    public static int Mix(int key)
    {
        return Mix32(key);
    }

    public static int Mix(float key)
    {
        return Mix32(FloatUtils.FloatToIntBits(key));
    }

    public static int Mix(double key)
    {
        return (int)Mix64(DoubleUtils.DoubleToInt64Bits(key));
    }

    public static int Mix(long key)
    {
        return (int)Mix64(key);
    }

    public static int Mix(object key)
    {
        return key == null ? 0 : Mix32(key.GetHashCode());
    }

    /// <summary>
    /// MH3's plain finalization step.
    /// </summary>
    public static int Mix32(int k)
    {
        k = (int)((k ^ (k >>> 16)) * 0x85ebca6b);
        k = (int)((k ^ (k >>> 13)) * 0xc2b2ae35);
        return k ^ (k >>> 16);
    }

    /// <summary>
    /// <para>
    /// Computes David Stafford variant 9 of 64bit mix function (MH3 finalization step, with different
    /// shifts and constants).
    /// </para>
    /// <para>
    /// Variant 9 is picked because it contains two 32-bit shifts which could be possibly optimized
    /// into better machine code.
    /// </para>
    /// </summary>
    /// <remarks>See "http://zimbry.blogspot.com/2011/09/better-bit-mixing-improving-on.html"</remarks>
    public static long Mix64(long z)
    {
        z = (z ^ (z >>> 32)) * 0x4cd6944c5cc20b6dL;
        z = (z ^ (z >>> 29)) * unchecked((long)0xfc12c5b19d3259e9L);
        return z ^ (z >>> 32);
    }

    private static readonly int PHI_C32 = unchecked((int)0x9e3779b9);
    private static readonly long PHI_C64 = unchecked((long)0x9e3779b97f4a7c15);
    public static int MixPhi(byte k)
    {
        int h = k * PHI_C32;
        return h ^ (h >>> 16);
    }

    public static int MixPhi(char k)
    {
        int h = k * PHI_C32;
        return h ^ (h >>> 16);
    }

    public static int MixPhi(short k)
    {
        int h = k * PHI_C32;
        return h ^ (h >>> 16);
    }

    public static int MixPhi(int k)
    {
        int h = k * PHI_C32;
        return h ^ (h >>> 16);
    }

    public static int MixPhi(float k)
    {
        int h = FloatUtils.FloatToIntBits(k) * PHI_C32;
        return h ^ (h >>> 16);
    }

    public static int MixPhi(double k)
    {
        long h = DoubleUtils.DoubleToInt64Bits(k) * PHI_C64;
        return (int)(h ^ (h >>> 32));
    }

    public static int MixPhi(long k)
    {
        long h = k * PHI_C64;
        return (int)(h ^ (h >>> 32));
    }

    public static int MixPhi(object k)
    {
        int h = (k == null ? 0 : k.GetHashCode() * PHI_C32);
        return h ^ (h >>> 16);
    }
}
