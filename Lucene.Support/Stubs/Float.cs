namespace Lucene.Support;

public class Float
{
    public const float POSITIVE_INFINITY = float.PositiveInfinity;
    public const float NEGATIVE_INFINITY = float.NegativeInfinity;
    public const float NaN = float.NaN;
    public const float MIN_NORMAL = 1.17549435E-38f;

    public static bool IsFinite(float f) => float.IsFinite(f);
    public static bool IsNaN(float f) => float.IsNaN(f);
    public static bool IsInfinite(float f) => float.IsInfinity(f);
    public static float IntBitsToFloat(int bits) => BitConverter.Int32BitsToSingle(bits);
    public static int FloatToRawIntBits(float value) => BitConverter.SingleToInt32Bits(value);
    public static int FloatToIntBits(float value) => float.IsNaN(value) ? 0x7fc00000 : BitConverter.SingleToInt32Bits(value);
    public static float ValueOf(float value) => value;
}
