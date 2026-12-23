using Lucene.Store;
using Lucene.Tests.Util;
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
public class TestDecompressLZ4 : LuceneTestCase
{
    /// <summary>
    /// Decodes a single match that starts copying at the first byte of a preset dictionary. A distance
    /// smaller than the length makes the match overlap its own output, so the expected output is the
    /// dictionary repeated with a period of {@code distance}.
    /// </summary>
    public virtual void TestOverlappingMatchesWithDictionaryAndPartialReads()
    {
        byte[] lastLiterals = new byte[] { 1, 2, 3, 4, 5 };
        int[] distances = new int[] { 1, 2, 3, 7, 8, 15, 16, 17, 31, 32, 63, 64, 65, 255, 65535 };
        // Covers both sides of the extension byte boundaries and of the bulk copy threshold.
        int[] lengths = new int[] { 4, 7, 8, 15, 16, 17, 18, 19, 31, 32, 63, 64, 65, 255, 256, 257, LZ4.MIN_BULK_OVERLAP_LEN - 1, LZ4.MIN_BULK_OVERLAP_LEN, LZ4.MIN_BULK_OVERLAP_LEN + 1, 511, 512, 513, 1024, 131089 };

        foreach (int distance in distances)
        {
            foreach (int length in lengths)
            {
                byte[] dictionary = new byte[distance];
                Random().NextBytes(dictionary);
                byte[] compressed = EncodeMatchAndLastLiterals(distance, length, lastLiterals);

                // The decoder stops once it has at least the requested number of bytes, so a request that
                // the match satisfies leaves the whole match decoded and the last literals unread.
                foreach (int requested in new int[] { 1, Math.Min(63, length), length, length + 5 })
                {
                    byte[] dest = new byte[distance + length + lastLiterals.Length];
                    Array.Copy(dictionary, 0, dest, 0, distance);
                    bool literalsRead = requested > length;

                    int end = LZ4.Decompress(new ByteArrayDataInput(compressed), requested, dest, distance);

                    AssertEquals(distance + length + (literalsRead ? lastLiterals.Length : 0), end);
                    AssertArrayEquals(dictionary, ArrayUtil.CopyOfSubArray(dest, 0, distance));
                    for (int i = 0; i < length; i++)
                    {
                        AssertEquals(dictionary[i % distance], dest[distance + i]);
                    }

                    if (literalsRead)
                    {
                        AssertArrayEquals(lastLiterals, ArrayUtil.CopyOfSubArray(dest, distance + length, dest.Length));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Encodes a sequence with just a match, then a final sequence with five literals.
    /// </summary>
    private static byte[] EncodeMatchAndLastLiterals(int distance, int length, byte[] lastLiterals)
    {
        if (Asserts.Enabled && !(lastLiterals.Length == 5))
            throw new InvalidOperationException("lastLiterals.Length==5");
        var @out = ByteBuffersDataOutput.NewResettableInstance();

        // Token: no literals in the high bits, length - MIN_MATCH in the low bits. A value of 15 means
        // that the rest of the length follows the distance as extension bytes.
        int encodedLength = length - LZ4.MIN_MATCH;
        @out.WriteByte((byte)Math.Min(15, encodedLength));
        @out.WriteShort((short)distance);
        if (encodedLength >= 15)
        {
            int remaining = encodedLength - 15;
            while (remaining >= 255)
            {
                @out.WriteByte((byte)255);
                remaining -= 255;
            }

            @out.WriteByte((byte)remaining);
        }

        // Token: five literals in the high bits, and no match since the block ends with the literals.
        @out.WriteByte((byte)(lastLiterals.Length << 4));
        @out.WriteBytes(lastLiterals, lastLiterals.Length);
        return @out.ToArrayCopy();
    }

    public virtual void TestDecompressOffset0()
    {
        byte[] input = new byte[]
        {
            0xE,
            0,
            0,
            7 << 4,
            0,
            0,
            0,
            0,
            0,
            0,
            0
        };
        byte[] output = new byte[18];
        var e = AssertThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => LZ4.Decompress(new ByteArrayDataInput(input), output.Length, output, 0)));
        AssertEquals("offset 0 is invalid", e.GetMessage());
    }

    public virtual void TestDecompressOffsetBeyondOutput()
    {
        // A match offset must not point before the start of the output, otherwise the match would
        // reference bytes that this call never decompressed.
        byte[] input = new byte[] {  /* token: 0 literals, match length 4 (MIN_MATCH) */ 0x0, /* offset 8, which is greater than the 0 bytes decompressed so far */ 8, 0, /* last literals */  /* token */ 7 << 4, /* literals */ 0, 0, 0, 0, 0, 0, 0 };

        byte[] output = new byte[18];

        var e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => LZ4.Decompress(new ByteArrayDataInput(input), output.Length, output, 0));
        AssertEquals("match offset 8 is invalid, only 0 bytes are available", e.GetMessage());
    }

    public virtual void TestDecompressOffsetBeyondOutputWithDictionary()
    {
        // With a preset dictionary the match offset may reach into the dictionary that the caller
        // placed in dest[dOff-dictLen:dOff], so the bound is dOff, not the number of bytes that this
        // call decompressed.
        byte[] input = new byte[] {  /* token: 0 literals, match length 4 (MIN_MATCH) */ 0x0, /* offset 5, one byte past the 4-byte dictionary */ 5, 0, /* last literals */  /* token */ 7 << 4, /* literals */ 0, 0, 0, 0, 0, 0, 0 };

        byte[] output = new byte[22];
        int dictLen = 4;

        var e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => LZ4.Decompress(new ByteArrayDataInput(input), 18, output, dictLen));
        AssertEquals("match offset 5 is invalid, only 4 bytes are available", e.GetMessage());
    }
}