using Lucene.Util;

namespace Lucene.Geo;

/// <summary>
/// reusable cartesian geometry encoding methods
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class XYEncodingUtils
{
    public static readonly double MIN_VAL_INCL = -float.MaxValue;
    public static readonly double MAX_VAL_INCL = float.MaxValue;
    // No instance:
    private XYEncodingUtils()
    {
    }

    /// <summary>
    /// validates value is a number and finite
    /// </summary>
    internal static float CheckVal(float x)
    {
        if (float.IsFinite(x) == false)
        {
            throw new ArgumentException("invalid value " + JavaText.Format(x) + "; must be between " + JavaText.Format(MIN_VAL_INCL) + " and " + JavaText.Format(MAX_VAL_INCL));
        }

        return x;
    }

    /// <summary>
    /// Quantizes double (64 bit) values into 32 bits
    /// </summary>
    /// <param name="x">cartesian value</param>
    /// <returns>encoded value as a 32-bit <c>int</c></returns>
    /// <exception cref="ArgumentException">if value is out of bounds</exception>
    public static int Encode(float x)
    {
        return NumericUtils.FloatToSortableInt(CheckVal(x));
    }

    /// <summary>
    /// Turns quantized value from <see cref="Encode"/> back into a double.
    /// </summary>
    /// <param name="encoded">encoded value: 32-bit quantized value.</param>
    /// <returns>decoded value value.</returns>
    public static float Decode(int encoded)
    {
        float result = NumericUtils.SortableIntToFloat(encoded);
        if (Asserts.Enabled && !(result >= MIN_VAL_INCL && result <= MAX_VAL_INCL))
            throw new InvalidOperationException("result>=MIN_VAL_INCL&&result<=MAX_VAL_INCL");
        return result;
    }

    /// <summary>
    /// Turns quantized value from byte array back into a double.
    /// </summary>
    /// <param name="src">byte array containing 4 bytes to decode at <c>offset</c></param>
    /// <param name="offset">offset into <c>src</c> to decode from.</param>
    /// <returns>decoded value.</returns>
    public static float Decode(byte[] src, int offset)
    {
        return Decode(NumericUtils.SortableBytesToInt(src, offset));
    }

    /// <summary>
    /// Convert an array of <c>float</c> numbers to <c>double</c> numbers.
    /// </summary>
    /// <param name="f">The input floats</param>
    /// <returns>Corresponding double array.</returns>
    public static double[] FloatArrayToDoubleArray(float[] f)
    {
        double[] d = new double[f.Length];
        for (int i = 0; i < f.Length; i++)
        {
            d[i] = f[i];
        }

        return d;
    }
}
