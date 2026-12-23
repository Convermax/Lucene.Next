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

namespace Lucene.Util.Fst;
internal class BitTableUtil
{
    /// <summary>
    /// Returns whether the bit at given zero-based index is set. <br>
    /// Example: bitIndex 10 means the third bit on the right of the second byte.
    /// </summary>
    /// <param name = "bitIndex">The bit zero-based index. It must be greater than or equal to 0, and strictly
    ///     less than {@code number of bit-table bytes * (sizeof(byte) * 8)}.</param>
    /// <param name = "reader">The {@link FST.BytesReader} to read. It must be positioned at the beginning of
    ///     the bit-table.</param>
    internal static bool IsBitSet(int bitIndex, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(bitIndex >= 0))
            throw new InvalidOperationException("bitIndex=" + bitIndex);
        reader.SkipBytes(bitIndex >> 3);
        return (ReadByte(reader) & (1L << (bitIndex & ((sizeof(byte) * 8) - 1)))) != 0;
    }

    /// <summary>
    /// Counts all bits set in the bit-table.
    /// </summary>
    /// <param name = "bitTableBytes">The number of bytes in the bit-table.</param>
    /// <param name = "reader">The {@link FST.BytesReader} to read. It must be positioned at the beginning of
    ///     the bit-table.</param>
    internal static int CountBits(int bitTableBytes, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(bitTableBytes >= 0))
            throw new InvalidOperationException("bitTableBytes=" + bitTableBytes);
        int bitCount = 0;
        for (int i = bitTableBytes >> 3; i > 0; i--)
        {
            // Count the bits set for all plain longs.
            bitCount += BitCount8Bytes(reader);
        }

        int numRemainingBytes;
        if ((numRemainingBytes = bitTableBytes & (sizeof(long)  - 1)) != 0)
        {
            bitCount += LongUtils.BitCount(ReadUpTo8Bytes(numRemainingBytes, reader));
        }

        return bitCount;
    }

    /// <summary>
    /// Counts the bits set up to the given bit zero-based index, exclusive. <br>
    /// In other words, how many 1s there are up to the bit at the given index excluded. <br>
    /// Example: bitIndex 10 means the third bit on the right of the second byte.
    /// </summary>
    /// <param name = "bitIndex">The bit zero-based index, exclusive. It must be greater than or equal to 0, and
    ///     less than or equal to {@code number of bit-table bytes * (sizeof(byte) * 8)}.</param>
    /// <param name = "reader">The {@link FST.BytesReader} to read. It must be positioned at the beginning of
    ///     the bit-table.</param>
    internal static int CountBitsUpTo(int bitIndex, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(bitIndex >= 0))
            throw new InvalidOperationException("bitIndex=" + bitIndex);
        int bitCount = 0;
        for (int i = bitIndex >> 6; i > 0; i--)
        {
            // Count the bits set for all plain longs.
            bitCount += BitCount8Bytes(reader);
        }

        int remainingBits;
        if ((remainingBits = bitIndex & ((sizeof(long) * 8) - 1)) != 0)
        {
            int numRemainingBytes = (remainingBits + ((sizeof(byte) * 8) - 1)) >> 3;
            // Prepare a mask with 1s on the right up to bitIndex exclusive.
            // Shifts are mod 64.
            long mask = (1L << bitIndex) - 1L;
            // Count the bits set only within the mask part, so up to bitIndex exclusive.
            bitCount += LongUtils.BitCount(ReadUpTo8Bytes(numRemainingBytes, reader) & mask);
        }

        return bitCount;
    }

    /// <summary>
    /// Returns the index of the next bit set following the given bit zero-based index. <br>
    /// For example with bits 100011: the next bit set after index=-1 is at index=0; the next bit set
    /// after index=0 is at index=1; the next bit set after index=1 is at index=5; there is no next bit
    /// set after index=5.
    /// </summary>
    /// <param name = "bitIndex">The bit zero-based index. It must be greater than or equal to -1, and strictly
    ///     less than {@code number of bit-table bytes * (sizeof(byte) * 8)}.</param>
    /// <param name = "bitTableBytes">The number of bytes in the bit-table.</param>
    /// <param name = "reader">The {@link FST.BytesReader} to read. It must be positioned at the beginning of
    ///     the bit-table.</param>
    /// <returns>The zero-based index of the next bit set after the provided {@code bitIndex}; or -1 if
    ///     none.</returns>
    internal static int NextBitSet(int bitIndex, int bitTableBytes, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(bitIndex >= -1 && bitIndex < bitTableBytes * (sizeof(byte) * 8)))
            throw new InvalidOperationException("bitIndex=" + bitIndex + " bitTableBytes=" + bitTableBytes);
        int byteIndex = bitIndex / (sizeof(byte) * 8);
        int mask = -1 << ((bitIndex + 1) & ((sizeof(byte) * 8) - 1));
        int i;
        if (mask == -1 && bitIndex != -1)
        {
            reader.SkipBytes(byteIndex + 1);
            i = 0;
        }
        else
        {
            reader.SkipBytes(byteIndex);
            i = (reader.ReadByte() & 0xFF) & mask;
        }

        while (i == 0)
        {
            if (++byteIndex == bitTableBytes)
            {
                return -1;
            }

            i = reader.ReadByte() & 0xFF;
        }

        return Integer.NumberOfTrailingZeros(i) + (byteIndex << 3);
    }

    /// <summary>
    /// Returns the index of the previous bit set preceding the given bit zero-based index. <br>
    /// For example with bits 100011: there is no previous bit set before index=0. the previous bit set
    /// before index=1 is at index=0; the previous bit set before index=5 is at index=1; the previous
    /// bit set before index=64 is at index=5;
    /// </summary>
    /// <param name = "bitIndex">The bit zero-based index. It must be greater than or equal to 0, and less than
    ///     or equal to {@code number of bit-table bytes * (sizeof(byte) * 8)}.</param>
    /// <param name = "reader">The {@link FST.BytesReader} to read. It must be positioned at the beginning of
    ///     the bit-table.</param>
    /// <returns>The zero-based index of the previous bit set before the provided {@code bitIndex}; or
    ///     -1 if none.</returns>
    internal static int PreviousBitSet(int bitIndex, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(bitIndex >= 0))
            throw new InvalidOperationException("bitIndex=" + bitIndex);
        int byteIndex = bitIndex >> 3;
        reader.SkipBytes(byteIndex);
        int mask = (1 << (bitIndex & ((sizeof(byte) * 8) - 1))) - 1;
        int i = (reader.ReadByte() & 0xFF) & mask;
        while (i == 0)
        {
            if (byteIndex-- == 0)
            {
                return -1;
            }

            // FST.BytesReader implementations support negative skip.
            reader.SkipBytes(-2);
            i = reader.ReadByte() & 0xFF;
        }

        return ((sizeof(int) * 8) - 1) - Integer.NumberOfLeadingZeros(i) + (byteIndex << 3);
    }

    private static long ReadByte(FST.BytesReader reader)
    {
        return reader.ReadByte() & 0xFFL;
    }

    private static long ReadUpTo8Bytes(int numBytes, FST.BytesReader reader)
    {
        if (Asserts.Enabled && !(numBytes > 0 && numBytes <= 8))
            throw new InvalidOperationException("numBytes=" + numBytes);
        long l = ReadByte(reader);
        int shift = 0;
        while (--numBytes != 0)
        {
            l |= ReadByte(reader) << (shift += 8);
        }

        return l;
    }

    private static int BitCount8Bytes(FST.BytesReader reader)
    {
        return LongUtils.BitCount(reader.ReadLong());
    }
}