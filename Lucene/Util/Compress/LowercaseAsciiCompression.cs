using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Util.Compress;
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
    /// Compress {@code in[0:len]} into {@code out}. This returns {@code false} if the content cannot
    /// be compressed. The number of bytes written is guaranteed to be less than {@code len} otherwise.
    /// </summary>
    public static bool Compress(byte[] @in, int len, byte[] tmp, Lucene.Store.DataOutput @out)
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
            tmp[i] = (byte)(((b & 0x1F) | ((b & 0x40) >>> 1)));
        }

        // 3. Now pack the bytes so that we record 4 ASCII chars in 3 bytes
        int o = 0;
        for (int i = compressedLen; i < len; ++i)
        {
            // bits 4-5
            tmp[o++] |=(byte)( (tmp[i] & 0x30) << 2);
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
                        @out.WriteByte((byte)(0xFF));
                        previousExceptionIndex += 0xFF;
                        @out.WriteByte(@in[previousExceptionIndex]);
                        numExceptions2++;
                    }

                    @out.WriteByte((byte)((i - previousExceptionIndex)));
                    previousExceptionIndex = i;
                    @out.WriteByte((byte)(b));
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
    /// Decompress data that has been compressed with {@link #compress(byte[], int, byte[],
    /// DataOutput)}. {@code len} must be the original length, not the compressed length.
    /// </summary>
    public static void Decompress(Lucene.Store.DataInput @in, byte[] @out, int len)
    {
        int saved = len >>> 2;
        int compressedLen = len - saved;
        // 1. Copy the packed bytes
        @in.ReadBytes(@out, 0, compressedLen);
        // 2. Restore the leading 2 bits of each packed byte into whole bytes
        for (int i = 0; i < saved; ++i)
        {
            @out[compressedLen + i] = (byte)((((@out[i] & 0xC0) >>> 2) | ((@out[saved + i] & 0xC0) >>> 4) | ((@out[(saved << 1) + i] & 0xC0) >>> 6)));
        }

        // 3. Move back to the original range. This loop gets auto-vectorized on JDK13+.
        for (int j = 0; j < len; ++j)
        {
            byte b = @out[j];
            @out[j] = (byte)((((b & 0x1F) | 0x20 | ((b & 0x20) << 1)) - 1));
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