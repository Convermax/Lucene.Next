using System.Numerics;
using Lucene.Store;

namespace Lucene.Util.Compress;

/// <summary>
/// Utility class that can efficiently compress arrays that mostly contain characters in the
/// [0x1F,0x3F) or [0x5F,0x7F) ranges, which notably include all digits, lowercase characters, '.',
/// '-' and '_'.
/// </summary>
public sealed class LowercaseAsciiCompression
{
    private static bool IsCompressible(int b)
    {
        int high3Bits = (b + 1) & ~0x1F;
        return high3Bits == 0x20 || high3Bits == 0x60;
    }

    private LowercaseAsciiCompression()
    {
    }

    /// <summary>
    /// Compress <c>in[0:len]</c> into <c>out</c>. This returns <c>false</c> if the content cannot
    /// be compressed. The number of bytes written is guaranteed to be less than <c>len</c> otherwise.
    /// </summary>
    public static bool Compress(byte[] @in, int len, byte[] tmp, DataOutput @out)
    {
        if (len < 8)
        {
            return false;
        }

        // 1. Count exceptions and fail compression if there are too many of them.
        int maxExceptions = len >>> 5;
        int previousExceptionIndex = 0;
        int numExceptions = 0;
        for (int i = 0; i < len; ++i)
        {
            int b = @in[i] & 0xFF;
            if (IsCompressible(b) == false)
            {
                while (i - previousExceptionIndex > 0xFF)
                {
                    ++numExceptions;
                    previousExceptionIndex += 0xFF;
                }

                if (++numExceptions > maxExceptions)
                {
                    return false;
                }

                previousExceptionIndex = i;
            }
        }

        if (Asserts.Enabled && !(numExceptions <= maxExceptions))
            throw new InvalidOperationException("numExceptions<=maxExceptions");
        // 2. Now move all bytes to the [0,0x40) range (6 bits). This loop gets auto-vectorized on
        // JDK13+.
        // ignores exceptions
        int compressedLen = len - (len >>> 2);
        if (Asserts.Enabled && !(compressedLen < len))
            throw new InvalidOperationException("compressedLen<len");
        for (int i = 0; i < len; ++i)
        {
            int b = (@in[i] & 0xFF) + 1;
            tmp[i] = (byte)((b & 0x1F) | ((b & 0x40) >>> 1));
        }

        // 3. Now pack the bytes so that we record 4 ASCII chars in 3 bytes
        int o = 0;
        for (int i = compressedLen; i < len; ++i)
        {
            // bits 4-5
            tmp[o++] |= (byte)((tmp[i] & 0x30) << 2);
        }

        for (int i = compressedLen; i < len; ++i)
        {
            // bits 2-3
            tmp[o++] |= (byte)((tmp[i] & 0x0C) << 4);
        }

        for (int i = compressedLen; i < len; ++i)
        {
            // bits 0-1
            tmp[o++] |= (byte)((tmp[i] & 0x03) << 6);
        }

        if (Asserts.Enabled && !(o <= compressedLen))
            throw new InvalidOperationException("o<=compressedLen");
        @out.WriteBytes(tmp, 0, compressedLen);
        // 4. Finally record exceptions
        @out.WriteVInt(numExceptions);
        if (numExceptions > 0)
        {
            previousExceptionIndex = 0;
            int numExceptions2 = 0;
            for (int i = 0; i < len; ++i)
            {
                int b = @in[i] & 0xFF;
                if (IsCompressible(b) == false)
                {
                    while (i - previousExceptionIndex > 0xFF)
                    {
                        // We record deltas between exceptions as bytes, so we need to create
                        // "artificial" exceptions if the delta between two of them is greater
                        // than the maximum unsigned byte value.
                        @out.WriteByte((byte)0xFF);
                        previousExceptionIndex += 0xFF;
                        @out.WriteByte(@in[previousExceptionIndex]);
                        numExceptions2++;
                    }

                    @out.WriteByte((byte)(i - previousExceptionIndex));
                    previousExceptionIndex = i;
                    @out.WriteByte((byte)b);
                    numExceptions2++;
                }
            }

            if (numExceptions != numExceptions2)
            {
                throw new InvalidOperationException("" + numExceptions + " <> " + numExceptions2 + " " + new BytesRef(@in, 0, len));
            }
        }

        return true;
    }

    /// <summary>
    /// Decompress data that has been compressed with <see cref="Compress(byte[], int, byte[], DataOutput)"/>. <c>len</c> must be the original length, not the compressed length.
    /// </summary>
    public static void Decompress(DataInput @in, byte[] @out, int len)
    {
        int saved = len >>> 2;
        int compressedLen = len - saved;
        // 1. Copy the packed bytes
        @in.ReadBytes(@out, 0, compressedLen);
        // 2. Restore the leading 2 bits of each packed byte into whole bytes. Java's compiler vectorizes this loop and the next one
        int i = 0;
        for (var leading = new Vector<byte>(0xC0); i <= saved - Vector<byte>.Count; i += Vector<byte>.Count)
        {
            // what is shifted stays within its byte
            Vector<ushort> bits45 = (new Vector<byte>(@out, i) & leading).As<byte, ushort>() >>> 2;
            Vector<ushort> bits23 = (new Vector<byte>(@out, saved + i) & leading).As<byte, ushort>() >>> 4;
            Vector<ushort> bits01 = (new Vector<byte>(@out, (saved << 1) + i) & leading).As<byte, ushort>() >>> 6;
            (bits45 | bits23 | bits01).As<ushort, byte>().CopyTo(@out, compressedLen + i);
        }

        for (; i < saved; ++i)
        {
            @out[compressedLen + i] = (byte)(((@out[i] & 0xC0) >>> 2) | ((@out[saved + i] & 0xC0) >>> 4) | ((@out[(saved << 1) + i] & 0xC0) >>> 6));
        }

        // 3. Move back to the original range. This loop gets auto-vectorized on JDK13+.
        int j = 0;
        for (var bit5 = new Vector<byte>(0x20); j <= len - Vector<byte>.Count; j += Vector<byte>.Count)
        {
            var b = new Vector<byte>(@out, j);
            Vector<byte> upper = b & bit5;
            (((b & new Vector<byte>(0x1F)) | bit5 | (upper + upper)) - Vector<byte>.One).CopyTo(@out, j);
        }

        for (; j < len; ++j)
        {
            byte b = @out[j];
            @out[j] = (byte)(((b & 0x1F) | 0x20 | ((b & 0x20) << 1)) - 1);
        }

        // 4. Restore exceptions
        int numExceptions = @in.ReadVInt();
        int k = 0;
        for (int exception = 0; exception < numExceptions; ++exception)
        {
            k += @in.ReadByte() & 0xFF;
            @out[k] = @in.ReadByte();
        }
    }
}
