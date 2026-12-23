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

namespace Lucene.Util;
public sealed class UnicodeUtil
{
    /// <summary>
    /// A binary term consisting of a number of 0xff bytes, likely to be bigger than other terms (e.g.
    /// collation keys) one would normally encounter, and definitely bigger than any UTF-8 terms.
    /// 
    /// <p>WARNING: This is not a valid UTF8 Term
    /// </summary>
    public static readonly BytesRef BIG_TERM = new BytesRef(Enumerable.Repeat(byte.MaxValue, 10).ToArray());
    // TODO this is unrelated here find a better place for it
    // no instance
    private UnicodeUtil()
    {
    }

    public static readonly int UNI_SUR_HIGH_START = 0xD800;
    public static readonly int UNI_SUR_HIGH_END = 0xDBFF;
    public static readonly int UNI_SUR_LOW_START = 0xDC00;
    public static readonly int UNI_SUR_LOW_END = 0xDFFF;
    public static readonly int UNI_REPLACEMENT_CHAR = 0xFFFD;
    private static readonly long UNI_MAX_BMP = 0x0000FFFF;
    private static readonly byte HALF_SHIFT = 10;
    private static readonly long HALF_MASK = 0x3FFL;
    private static readonly int SURROGATE_OFFSET = Character.MinSupplementaryCodePoint - (UNI_SUR_HIGH_START << HALF_SHIFT) - UNI_SUR_LOW_START;
    /// <summary>
    /// Maximum number of UTF8 bytes per UTF16 character.
    /// </summary>
    public static readonly int MAX_UTF8_BYTES_PER_CHAR = 3;
    /// <summary>
    /// Max charCount where the string's UTF-8 byte count is guaranteed to need only a 1-byte VInt
    /// </summary>
    public static readonly int MAX_CHARS_FOR_1_BYTE_VINT = 127 / MAX_UTF8_BYTES_PER_CHAR;
    /// <summary>
    /// Encode characters from a char[] source, starting at offset for length chars. It is the
    /// responsibility of the caller to make sure that the destination array is large enough.
    /// </summary>
    public static int UTF16toUTF8(char[] source, int offset, int length, byte[] @out)
    {
        int upto = 0;
        int i = offset;
        int end = offset + length;
        while (i < end)
        {
            int code = (int)(source[i++]);
            if (code < 0x80)
                @out[upto++] = (byte)(code);
            else if (code < 0x800)
            {
                @out[upto++] = (byte)((0xC0 | (code >> 6)));
                @out[upto++] = (byte)((0x80 | (code & 0x3F)));
            }
            else if (code < 0xD800 || code > 0xDFFF)
            {
                @out[upto++] = (byte)((0xE0 | (code >> 12)));
                @out[upto++] = (byte)((0x80 | ((code >> 6) & 0x3F)));
                @out[upto++] = (byte)((0x80 | (code & 0x3F)));
            }
            else
            {
                // surrogate pair
                // confirm valid high surrogate
                if (code < 0xDC00 && i < end)
                {
                    int utf32 = (int)(source[i]);
                    // confirm valid low surrogate and write pair
                    if (utf32 >= 0xDC00 && utf32 <= 0xDFFF)
                    {
                        utf32 = (code << 10) + utf32 + SURROGATE_OFFSET;
                        i++;
                        @out[upto++] = (byte)((0xF0 | (utf32 >> 18)));
                        @out[upto++] = (byte)((0x80 | ((utf32 >> 12) & 0x3F)));
                        @out[upto++] = (byte)((0x80 | ((utf32 >> 6) & 0x3F)));
                        @out[upto++] = (byte)((0x80 | (utf32 & 0x3F)));
                        continue;
                    }
                }

                // replace unpaired surrogate or out-of-order low surrogate
                // with substitution character
                @out[upto++] = (byte)(0xEF);
                @out[upto++] = (byte)(0xBF);
                @out[upto++] = (byte)(0xBD);
            }
        }

        // assert matches(source, offset, length, out, upto);
        return upto;
    }

    /// <summary>
    /// Encode characters from this String, starting at offset for length characters. It is the
    /// responsibility of the caller to make sure that the destination array is large enough.
    /// </summary>
    public static int UTF16toUTF8(ICharSequence s, int offset, int length, byte[] @out)
    {
        return UTF16toUTF8(s, offset, length, @out, 0);
    }

    /// <summary>
    /// Encode characters from this String, starting at offset for length characters. Output to the
    /// destination array will begin at {@code outOffset}. It is the responsibility of the caller to
    /// make sure that the destination array is large enough.
    /// 
    /// <p>note this method returns the final output offset (outOffset + number of bytes written)
    /// </summary>
    public static int UTF16toUTF8(ICharSequence s, int offset, int length, byte[] @out, int outOffset)
    {
        int end = offset + length;
        int upto = outOffset;
        for (int i = offset; i < end; i++)
        {
            int code = (int)(s.CharAt(i));
            if (code < 0x80)
                @out[upto++] = (byte)(code);
            else if (code < 0x800)
            {
                @out[upto++] = (byte)((0xC0 | (code >> 6)));
                @out[upto++] = (byte)((0x80 | (code & 0x3F)));
            }
            else if (code < 0xD800 || code > 0xDFFF)
            {
                @out[upto++] = (byte)((0xE0 | (code >> 12)));
                @out[upto++] = (byte)((0x80 | ((code >> 6) & 0x3F)));
                @out[upto++] = (byte)((0x80 | (code & 0x3F)));
            }
            else
            {
                // surrogate pair
                // confirm valid high surrogate
                if (code < 0xDC00 && (i < end - 1))
                {
                    int utf32 = (int)(s.CharAt(i + 1));
                    // confirm valid low surrogate and write pair
                    if (utf32 >= 0xDC00 && utf32 <= 0xDFFF)
                    {
                        utf32 = (code << 10) + utf32 + SURROGATE_OFFSET;
                        i++;
                        @out[upto++] = (byte)((0xF0 | (utf32 >> 18)));
                        @out[upto++] = (byte)((0x80 | ((utf32 >> 12) & 0x3F)));
                        @out[upto++] = (byte)((0x80 | ((utf32 >> 6) & 0x3F)));
                        @out[upto++] = (byte)((0x80 | (utf32 & 0x3F)));
                        continue;
                    }
                }

                // replace unpaired surrogate or out-of-order low surrogate
                // with substitution character
                @out[upto++] = (byte)(0xEF);
                @out[upto++] = (byte)(0xBF);
                @out[upto++] = (byte)(0xBD);
            }
        }

        // assert matches(s, offset, length, out, upto);
        return upto;
    }

    /// <summary>
    /// Calculates the number of UTF8 bytes necessary to write a UTF16 string.
    /// </summary>
    /// <returns>the number of bytes written</returns>
    public static int CalcUTF16toUTF8Length(string s, int offset, int len)
    {
        int end = offset + len;
        int res = 0;
        for (int i = offset; i < end; i++)
        {
            int code = (int)(s.CharAt(i));
            if (code < 0x80)
                res++;
            else if (code < 0x800)
            {
                res += 2;
            }
            else if (code < 0xD800 || code > 0xDFFF)
            {
                res += 3;
            }
            else
            {
                // surrogate pair
                // confirm valid high surrogate
                if (code < 0xDC00 && (i < end - 1))
                {
                    int utf32 = (int)(s.CharAt(i + 1));
                    // confirm valid low surrogate and write pair
                    if (utf32 >= 0xDC00 && utf32 <= 0xDFFF)
                    {
                        i++;
                        res += 4;
                        continue;
                    }
                }

                res += 3;
            }
        }

        return res;
    }

    // Only called from assert
    /*
     private static boolean matches(char[] source, int offset, int length, byte[] result, int upto) {
     try {
     String s1 = new String(source, offset, length);
     String s2 = new String(result, 0, upto, StandardCharsets.UTF_8);
     if (!s1.equals(s2)) {
     //System.out.println("DIFF: s1 len=" + s1.length());
     //for(int i=0;i<s1.length();i++)
     //  System.out.println("    " + i + ": " + (int) s1.charAt(i));
     //System.out.println("s2 len=" + s2.length());
     //for(int i=0;i<s2.length();i++)
     //  System.out.println("    " + i + ": " + (int) s2.charAt(i));
     
     // If the input string was invalid, then the
     // difference is OK
     if (!validUTF16String(s1))
     return true;
     
     return false;
     }
     return s1.equals(s2);
     } catch (UnsupportedEncodingException uee) {
     return false;
     }
     }
     
     // Only called from assert
     private static boolean matches(String source, int offset, int length, byte[] result, int upto) {
     try {
     String s1 = source.substring(offset, offset+length);
     String s2 = new String(result, 0, upto, StandardCharsets.UTF_8);
     if (!s1.equals(s2)) {
     // Allow a difference if s1 is not valid UTF-16
     
     //System.out.println("DIFF: s1 len=" + s1.length());
     //for(int i=0;i<s1.length();i++)
     //  System.out.println("    " + i + ": " + (int) s1.charAt(i));
     //System.out.println("  s2 len=" + s2.length());
     //for(int i=0;i<s2.length();i++)
     //  System.out.println("    " + i + ": " + (int) s2.charAt(i));
     
     // If the input string was invalid, then the
     // difference is OK
     if (!validUTF16String(s1))
     return true;
     
     return false;
     }
     return s1.equals(s2);
     } catch (UnsupportedEncodingException uee) {
     return false;
     }
     }
     */
    public static bool ValidUTF16String(ICharSequence s)
    {
        int size = s.Length;
        for (int i = 0; i < size; i++)
        {
            char ch = s.CharAt(i);
            if (ch >= UNI_SUR_HIGH_START && ch <= UNI_SUR_HIGH_END)
            {
                if (i < size - 1)
                {
                    i++;
                    char nextCH = s.CharAt(i);
                    if (nextCH >= UNI_SUR_LOW_START && nextCH <= UNI_SUR_LOW_END)
                    {
                    }
                    else
                        // Unmatched high surrogate
                        return false;
                }
                else
                    // Unmatched high surrogate
                    return false;
            }
            else if (ch >= UNI_SUR_LOW_START && ch <= UNI_SUR_LOW_END)
                // Unmatched low surrogate
                return false;
        }

        return true;
    }

    public static bool ValidUTF16String(char[] s, int size)
    {
        for (int i = 0; i < size; i++)
        {
            char ch = s[i];
            if (ch >= UNI_SUR_HIGH_START && ch <= UNI_SUR_HIGH_END)
            {
                if (i < size - 1)
                {
                    i++;
                    char nextCH = s[i];
                    if (nextCH >= UNI_SUR_LOW_START && nextCH <= UNI_SUR_LOW_END)
                    {
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    return false;
                }
            }
            else if (ch >= UNI_SUR_LOW_START && ch <= UNI_SUR_LOW_END)
                // Unmatched low surrogate
                return false;
        }

        return true;
    }

    // Borrowed from Python's 3.1.2 sources,
    // Objects/unicodeobject.c, and modified (see commented
    // out section, and the -1s) to disallow the reserved for
    // future (RFC 3629) 5/6 byte sequence characters, and
    // invalid 0xFE and 0xFF bytes.
    /// <summary>
    /// Map UTF-8 encoded prefix byte to sequence length. -1 (0xFF) means illegal prefix. see RFC 2279
    /// for details
    /// </summary>
    internal static readonly int[] utf8CodeLength;
    static UnicodeUtil()
    {
        int v = int.MinValue;
        // Build the codes from a rectangular array, otherwise the formatter
        // puts each value on a single line. Hard to fix in any other way.
        utf8CodeLength = DummyArrays.Stream(new int[][] { new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, new[] { v, v, v, v, v, v, v, v, v, v, v, v, v, v, v, v }, new[] { v, v, v, v, v, v, v, v, v, v, v, v, v, v, v, v }, new[] { v, v, v, v, v, v, v, v, v, v, v, v, v, v, v, v }, new[] { v, v, v, v, v, v, v, v, v, v, v, v, v, v, v, v }, new[] { 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 }, new[] { 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 }, new[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3 }, new[] { 4, 4, 4, 4, 4, 4, 4, 4 } }).FlatMapToInt(DummyArrays.Stream).ToArray();
    }

    /// <summary>
    /// Returns the number of code points in this UTF8 sequence.
    /// 
    /// <p>This method assumes valid UTF8 input. This method <strong>does not perform</strong> full
    /// UTF8 validation, it will check only the first byte of each codepoint (for multi-byte sequences
    /// any bytes after the head are skipped).
    /// </summary>
    /// <exception cref = "IllegalArgumentException">If invalid codepoint header byte occurs or the content is
    ///     prematurely truncated.</exception>
    public static int CodePointCount(BytesRef utf8)
    {
        int pos = utf8.offset;
        int limit = pos + utf8.length;
        byte[] bytes = utf8.bytes;
        int codePointCount = 0;
        for (; pos < limit; codePointCount++)
        {
            int v = bytes[pos] & 0xFF;
            if (v < 0x80)
            {
                pos += 1;
                continue;
            }

            if (v >= 0xc0)
            {
                if (v < 0xe0)
                {
                    pos += 2;
                    continue;
                }

                if (v < 0xf0)
                {
                    pos += 3;
                    continue;
                }

                if (v < 0xf8)
                {
                    pos += 4;
                    continue;
                } // fallthrough, consider 5 and 6 byte sequences invalid.
            }

            // Anything not covered above is invalid UTF8.
            throw new ArgumentException();
        }

        // Check if we didn't go over the limit on the last character.
        if (pos > limit)
            throw new ArgumentException();
        return codePointCount;
    }

    /// <summary>
    /// This method assumes valid UTF8 input. This method <strong>does not perform</strong> full UTF8
    /// validation, it will check only the first byte of each codepoint (for multi-byte sequences any
    /// bytes after the head are skipped). It is the responsibility of the caller to make sure that the
    /// destination array is large enough.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">If invalid codepoint header byte occurs or the content is
    ///     prematurely truncated.</exception>
    public static int UTF8toUTF32(BytesRef utf8, int[] ints)
    {
        // TODO: ints must not be null, should be an assert
        int utf32Count = 0;
        int utf8Upto = utf8.offset;
        byte[] bytes = utf8.bytes;
        int utf8Limit = utf8.offset + utf8.length;
        UTF8CodePoint reuse = null;
        while (utf8Upto < utf8Limit)
        {
            reuse = CodePointAt(bytes, utf8Upto, reuse);
            ints[utf32Count++] = reuse.codePoint;
            utf8Upto += reuse.numBytes;
        }

        return utf32Count;
    }

    /// <summary>
    /// Computes the codepoint and codepoint length (in bytes) of the specified {@code offset} in the
    /// provided {@code utf8} byte array, assuming UTF8 encoding. As with other related methods in this
    /// class, this assumes valid UTF8 input and <strong>does not perform</strong> full UTF8
    /// validation. Passing invalid UTF8 or a position that is not a valid header byte position may
    /// result in undefined behavior. This makes no attempt to synchronize or validate.
    /// </summary>
    public static UTF8CodePoint CodePointAt(byte[] utf8, int pos, UTF8CodePoint reuse)
    {
        if (reuse == null)
        {
            reuse = new UTF8CodePoint();
        }

        int leadByte = utf8[pos] & 0xFF;
        int numBytes = utf8CodeLength[leadByte];
        reuse.numBytes = numBytes;
        int v;
        switch (numBytes)
        {
            case 1:
            {
                reuse.codePoint = leadByte;
                return reuse;
            }

            case 2:
                v = leadByte & 31;
                break;
            case 3:
                v = leadByte & 15;
                break;
            case 4:
                v = leadByte & 7;
                break;
            default:
                throw new ArgumentException("Invalid UTF8 header byte: 0x" + Integer.ToHexString(leadByte));
                break;
        }

        // TODO: this may read past utf8's limit.
        int limit = pos + numBytes;
        pos++;
        while (pos < limit)
        {
            v = v << 6 | utf8[pos++] & 63;
        }

        reuse.codePoint = v;
        return reuse;
    }

    /// <summary>
    /// Holds a codepoint along with the number of bytes required to represent it in UTF8
    /// </summary>
    public sealed class UTF8CodePoint
    {
        public int codePoint;
        public int numBytes;
    }

    /// <summary>
    /// Shift value for lead surrogate to form a supplementary character.
    /// </summary>
    private static readonly int LEAD_SURROGATE_SHIFT_ = 10;
    /// <summary>
    /// Mask to retrieve the significant value from a trail surrogate.
    /// </summary>
    private static readonly int TRAIL_SURROGATE_MASK_ = 0x3FF;
    /// <summary>
    /// Trail surrogate minimum value
    /// </summary>
    private static readonly int TRAIL_SURROGATE_MIN_VALUE = 0xDC00;
    /// <summary>
    /// Lead surrogate minimum value
    /// </summary>
    private static readonly int LEAD_SURROGATE_MIN_VALUE = 0xD800;
    /// <summary>
    /// The minimum value for Supplementary code points
    /// </summary>
    private static readonly int SUPPLEMENTARY_MIN_VALUE = 0x10000;
    /// <summary>
    /// Value that all lead surrogate starts with
    /// </summary>
    private static readonly int LEAD_SURROGATE_OFFSET_ = LEAD_SURROGATE_MIN_VALUE - (SUPPLEMENTARY_MIN_VALUE >> LEAD_SURROGATE_SHIFT_);
    /// <summary>
    /// Cover JDK 1.5 API. Create a String from an array of codePoints.
    /// </summary>
    /// <param name = "codePoints">The code array</param>
    /// <param name = "offset">The start of the text in the code point array</param>
    /// <param name = "count">The number of code points</param>
    /// <returns>a String representing the code points between offset and count</returns>
    /// <exception cref = "IllegalArgumentException">If an invalid code point is encountered</exception>
    /// <exception cref = "IndexOutOfRangeException">If the offset or count are out of bounds.</exception>
    public static string NewString(int[] codePoints, int offset, int count)
    {
        if (count < 0)
        {
            throw new ArgumentException();
        }

        char[] chars = new char[count];
        int w = 0;
        for (int r = offset, e = offset + count; r < e; ++r)
        {
            int cp = codePoints[r];
            if (cp < 0 || cp > 0x10ffff)
            {
                throw new ArgumentException();
            }

            while (true)
            {
                try
                {
                    if (cp < 0x010000)
                    {
                        chars[w] = (char)(cp);
                        w++;
                    }
                    else
                    {
                        chars[w] = (char)((LEAD_SURROGATE_OFFSET_ + (cp >> LEAD_SURROGATE_SHIFT_)));
                        chars[w + 1] = (char)((TRAIL_SURROGATE_MIN_VALUE + (cp & TRAIL_SURROGATE_MASK_)));
                        w += 2;
                    }

                    break;
                }
                catch (IndexOutOfRangeException _)
                {
                    int newlen = (int)((Math.Ceiling((double)(codePoints.Length) * (w + 2) / (r - offset + 1))));
                    char[] temp = new char[newlen];
                    Array.Copy(chars, 0, temp, 0, w);
                    chars = temp;
                }
            }
        }

        return new string (chars, 0, w);
    }

    // for debugging
    public static string ToHexString(string s)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s.CharAt(i);
            if (i > 0)
            {
                sb.Append(' ');
            }

            if (ch < 128)
            {
                sb.Append(ch);
            }
            else
            {
                if (ch >= UNI_SUR_HIGH_START && ch <= UNI_SUR_HIGH_END)
                {
                    sb.Append("H:");
                }
                else if (ch >= UNI_SUR_LOW_START && ch <= UNI_SUR_LOW_END)
                {
                    sb.Append("L:");
                }
                else if (ch > UNI_SUR_LOW_END)
                {
                    if (ch == 0xffff)
                    {
                        sb.Append("F:");
                    }
                    else
                    {
                        sb.Append("E:");
                    }
                }

                sb.Append("0x").Append(Integer.ToHexString(ch));
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Interprets the given byte array as UTF-8 and converts to UTF-16. It is the responsibility of
    /// the caller to make sure that the destination array is large enough.
    /// 
    /// <p>NOTE: Full characters are read, even if this reads past the length passed (and can result in
    /// an ArrayOutOfBoundsException if invalid UTF-8 is passed). Explicit checks for valid UTF-8 are
    /// not performed.
    /// </summary>
     // TODO: broken if chars.offset != 0
    public static int UTF8toUTF16(byte[] utf8, int offset, int length, char[] @out)
    {
        int out_offset = 0;
        int limit = offset + length;
        while (offset < limit)
        {
            int b = utf8[offset++] & 0xff;
            if (b < 0xc0)
            {
                if (Asserts.Enabled && !(b < 0x80))
                    throw new InvalidOperationException("b<0x80");
                @out[out_offset++] = (char)(b);
            }
            else if (b < 0xe0)
            {
                @out[out_offset++] = (char)((((b & 0x1f) << 6) + (utf8[offset++] & 0x3f)));
            }
            else if (b < 0xf0)
            {
                @out[out_offset++] = (char)((((b & 0xf) << 12) + ((utf8[offset] & 0x3f) << 6) + (utf8[offset + 1] & 0x3f)));
                offset += 2;
            }
            else
            {
                if (Asserts.Enabled && !(b < 0xf8))
                    throw new InvalidOperationException("b = 0x" + Integer.ToHexString(b));
                int ch = ((b & 0x7) << 18) + ((utf8[offset] & 0x3f) << 12) + ((utf8[offset + 1] & 0x3f) << 6) + (utf8[offset + 2] & 0x3f);
                offset += 3;
                if (ch < UNI_MAX_BMP)
                {
                    @out[out_offset++] = (char)(ch);
                }
                else
                {
                    int chHalf = ch - 0x0010000;
                    @out[out_offset++] = (char)(((chHalf >> 10) + 0xD800));
                    @out[out_offset++] = (char)(((chHalf & HALF_MASK) + 0xDC00));
                }
            }
        }

        return out_offset;
    }

    /// <summary>
    /// Returns the maximum number of utf8 bytes required to encode a utf16 (e.g., java char[], String)
    /// </summary>
    public static int MaxUTF8Length(int utf16Length)
    {
        return checked(utf16Length* MAX_UTF8_BYTES_PER_CHAR);
    }

    /// <summary>
    /// Utility method for {@link #UTF8toUTF16(byte[], int, int, char[])}
    /// </summary>
    /// <remarks>@see#UTF8toUTF16(byte[], int, int, char[])</remarks>
    public static int UTF8toUTF16(BytesRef bytesRef, char[] chars)
    {
        return UTF8toUTF16(bytesRef.bytes, bytesRef.offset, bytesRef.length, chars);
    }

    /// <summary>
    /// Returns the Unicode simple case folding of {@code codepoint}.
    /// </summary>
    public static int FoldCase(int codepoint)
    {
        return SimpleCaseFolding.Fold(codepoint);
    }
}