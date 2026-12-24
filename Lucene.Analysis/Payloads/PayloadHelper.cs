using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public class PayloadHelper
{
    public static byte[] EncodeFloat(float payload)
    {
        return EncodeFloat(payload, new byte[4], 0);
    }

    public static byte[] EncodeFloat(float payload, byte[] data, int offset)
    {
        BitUtil.VH_BE_FLOAT.Set(data, offset, payload);
        return data;
    }

    public static byte[] EncodeInt(int payload)
    {
        return EncodeInt(payload, new byte[4], 0);
    }

    public static byte[] EncodeInt(int payload, byte[] data, int offset)
    {
        BitUtil.VH_BE_INT.Set(data, offset, payload);
        return data;
    }

    /// <summary>
    /// </summary>
    /// <returns>the decoded float</returns>
    /// <remarks>
    /// @see#decodeFloat(byte[], int)
    /// @see#encodeFloat(float)
    /// </remarks>
    public static float DecodeFloat(byte[] bytes)
    {
        return DecodeFloat(bytes, 0);
    }

    /// <summary>
    /// Decode the payload that was encoded using {@link #encodeFloat(float)}. NOTE: the length of the
    /// array must be at least offset + 4 long.
    /// </summary>
    /// <param name = "bytes">The bytes to decode</param>
    /// <param name = "offset">The offset into the array.</param>
    /// <returns>The float that was encoded</returns>
    /// <remarks>@see#encodeFloat(float)</remarks>
    public static float DecodeFloat(byte[] bytes, int offset)
    {
        return (float)(BitUtil.VH_BE_FLOAT.Get(bytes, offset));
    }

    public static int DecodeInt(byte[] bytes, int offset)
    {
        return (int)(BitUtil.VH_BE_INT.Get(bytes, offset));
    }
}
