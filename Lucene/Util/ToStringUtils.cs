using System.Text;

namespace Lucene.Util;

/// <summary>
/// Helper methods to ease implementing <c>object.ToString()</c>.
/// </summary>
public sealed class ToStringUtils
{
    // no instance
    private ToStringUtils()
    {
    }

    public static void ByteArray(StringBuilder buffer, byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            buffer.Append("b[").Append(i).Append("]=").Append(bytes[i]);
            if (i < bytes.Length - 1)
            {
                buffer.Append(',');
            }
        }
    }

    private static readonly char[] Hex = "0123456789abcdef".ToCharArray();
    /// <summary>
    /// Unlike <c>long.ToHexString(long)</c> returns a String with a "0x" prefix and all the leading
    /// zeros.
    /// </summary>
    public static string LongHex(long x)
    {
        char[] asHex = new char[16];
        for (int i = 16; --i >= 0; x >>>= 4)
        {
            asHex[i] = Hex[(int)x & 0x0F];
        }

        return "0x" + new string(asHex);
    }

    /// <summary>
    /// Builds a String with both textual representation of the <see cref="BytesRef"/> data and the bytes hex
    /// values. For example: <c>"hello [68 65 6c 6c 6f]"</c>. If the content is not a valid UTF-8
    /// sequence, only the bytes hex values are returned, as per <see cref="BytesRef.ToString()"/>.
    /// </summary>
    public static string BytesRefToString(BytesRef b)
    {
        if (b == null)
        {
            return "null";
        }

        try
        {
            return b.Utf8ToString() + " " + b;
        }
        catch (InvalidOperationException)
        {
            // If BytesRef isn't actually UTF-8, or it's e.g. a prefix of UTF-8
            // that ends mid-unicode-char, we fall back to hex:
            return b.ToString();
        }
        catch (Exception)
        {
            // If BytesRef isn't actually UTF-8, or it's e.g. a prefix of UTF-8
            // that ends mid-unicode-char, we fall back to hex:
            return b.ToString();
        }
    }

    public static string BytesRefToString(BytesRefBuilder b)
    {
        return BytesRefToString(b.Get());
    }

    public static string BytesRefToString(byte[] b)
    {
        return BytesRefToString(new BytesRef(b));
    }
}
