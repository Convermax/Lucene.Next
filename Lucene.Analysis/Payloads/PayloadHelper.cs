using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Utility methods for encoding payloads.
/// </summary>
public class PayloadHelper
{
    public static byte[] EncodeFloat(float payload)
    {
        return EncodeFloat(payload, new byte[4], 0);
    }

    public static byte[] EncodeFloat(float payload, byte[] data, int offset)
    {
        BitUtil.VhBeFloat.Set(data, offset, payload);
        return data;
    }

    public static byte[] EncodeInt(int payload)
    {
        return EncodeInt(payload, new byte[4], 0);
    }

    public static byte[] EncodeInt(int payload, byte[] data, int offset)
    {
        BitUtil.VhBeInt.Set(data, offset, payload);
        return data;
    }

    /// <returns>the decoded float</returns>
    /// <seealso cref="DecodeFloat(byte[], int)"/>
    /// <seealso cref="EncodeFloat(float)"/>
    public static float DecodeFloat(byte[] bytes)
    {
        return DecodeFloat(bytes, 0);
    }

    /// <summary>
    /// Decode the payload that was encoded using <see cref="EncodeFloat(float)"/>. NOTE: the length of the
    /// array must be at least offset + 4 long.
    /// </summary>
    /// <param name="bytes">The bytes to decode</param>
    /// <param name="offset">The offset into the array.</param>
    /// <returns>The float that was encoded</returns>
    /// <seealso cref="EncodeFloat(float)"/>
    public static float DecodeFloat(byte[] bytes, int offset)
    {
        return (float)BitUtil.VhBeFloat.Get(bytes, offset);
    }

    public static int DecodeInt(byte[] bytes, int offset)
    {
        return (int)BitUtil.VhBeInt.Get(bytes, offset);
    }
}
