namespace Lucene.Support;

public class Float
{
    public const float PositiveInfinity = float.PositiveInfinity;
    public const float NegativeInfinity = float.NegativeInfinity;
    public const float NaN = float.NaN;
    public const float MinNormal = 1.17549435E-38f;

    public static bool IsFinite(float f) => float.IsFinite(f);
    public static bool IsNaN(float f) => float.IsNaN(f);
    public static bool IsInfinite(float f) => float.IsInfinity(f);
    public static float IntBitsToFloat(int bits) => BitConverter.Int32BitsToSingle(bits);
    public static int FloatToRawIntBits(float value) => BitConverter.SingleToInt32Bits(value);
}
