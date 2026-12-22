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

namespace Lucene.Store;
public class TestBufferedChecksum : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Checksum c = new BufferedChecksum(new CRC32());
        c.Update(1);
        c.Update(2);
        c.Update(3);
        AssertEquals(1438416925L, c.GetValue());
    }

    public virtual void TestRandom()
    {
        Checksum c1 = new CRC32();
        Checksum c2 = new BufferedChecksum(new CRC32());
        int iterations = AtLeast(10000);
        for (int i = 0; i < iterations; i++)
        {
            switch (Random().NextInt(4))
            {
                case 0:
                    // update(byte[], int, int)
                    int length = Random().NextInt(1024);
                    byte[] bytes = new byte[length];
                    Random().NextBytes(bytes);
                    c1.Update(bytes, 0, bytes.Length);
                    c2.Update(bytes, 0, bytes.Length);
                    break;
                case 1:
                    // update(int)
                    int b = Random().NextInt(256);
                    c1.Update(b);
                    c2.Update(b);
                    break;
                case 2:
                    // reset()
                    c1.Reset();
                    c2.Reset();
                    break;
                case 3:
                    // getValue()
                    AssertEquals(c1.GetValue(), c2.GetValue());
                    break;
            }
        }

        AssertEquals(c1.GetValue(), c2.GetValue());
    }

    public virtual void TestDifferentInputTypes()
    {
        Checksum crc = new CRC32();
        BufferedChecksum buffered = new BufferedChecksum(new CRC32());
        int iterations = AtLeast(1000);
        for (int i = 0; i < iterations; i++)
        {
            byte[] input = new byte[4096];
            Random().NextBytes(input);
            crc.Update(input);
            long checksum = crc.GetValue();
            crc.Reset();
            UpdateByShorts(checksum, buffered, input);
            UpdateByInts(checksum, buffered, input);
            UpdateByLongs(checksum, buffered, input);
            UpdateByChunkOfBytes(checksum, buffered, input);
            UpdateByChunkOfLongs(checksum, buffered, input);
        }
    }

    private void UpdateByChunkOfBytes(long expected, BufferedChecksum checksum, byte[] input)
    {
        for (int i = 0; i < input.Length; i++)
        {
            checksum.Update(input[i]);
        }

        CheckChecksumValueAndReset(expected, checksum);
        checksum.Update(input);
        CheckChecksumValueAndReset(expected, checksum);
        int iterations = AtLeast(10);
        for (int ite = 0; ite < iterations; ite++)
        {
            int len0 = Random().NextInt(input.Length / 2);
            checksum.Update(input, 0, len0);
            checksum.Update(input, len0, input.Length - len0);
            CheckChecksumValueAndReset(expected, checksum);
            checksum.Update(input, 0, len0);
            int len1 = Random().NextInt(input.Length / 4);
            for (int i = 0; i < len1; i++)
            {
                checksum.Update(input[len0 + i]);
            }

            checksum.Update(input, len0 + len1, input.Length - len1 - len0);
            CheckChecksumValueAndReset(expected, checksum);
        }
    }

    private void UpdateByShorts(long expected, BufferedChecksum checksum, byte[] input)
    {
        int ix = ShiftArray(checksum, input);
        while (ix <= input.Length - sizeof(short))
        {
            checksum.UpdateShort((short)(BitUtil.VH_LE_SHORT.Get(input, ix)));
            ix += sizeof(short);
        }

        checksum.Update(input, ix, input.Length - ix);
        CheckChecksumValueAndReset(expected, checksum);
    }

    private void UpdateByInts(long expected, BufferedChecksum checksum, byte[] input)
    {
        int ix = ShiftArray(checksum, input);
        while (ix <= input.Length - sizeof(int))
        {
            checksum.UpdateInt((int)(BitUtil.VH_LE_INT.Get(input, ix)));
            ix += sizeof(int);
        }

        checksum.Update(input, ix, input.Length - ix);
        CheckChecksumValueAndReset(expected, checksum);
    }

    private void UpdateByLongs(long expected, BufferedChecksum checksum, byte[] input)
    {
        int ix = ShiftArray(checksum, input);
        while (ix <= input.Length - sizeof(long) )
        {
            checksum.UpdateLong((long)(BitUtil.VH_LE_LONG.Get(input, ix)));
            ix += sizeof(long) ;
        }

        checksum.Update(input, ix, input.Length - ix);
        CheckChecksumValueAndReset(expected, checksum);
    }

    private static int ShiftArray(BufferedChecksum checksum, byte[] input)
    {
        int ix = Random().NextInt(input.Length / 4);
        checksum.Update(input, 0, ix);
        return ix;
    }

    private void UpdateByChunkOfLongs(long expected, BufferedChecksum checksum, byte[] input)
    {
        int ix = Random().NextInt(input.Length / 4);
        int remaining = sizeof(long)  - ix & 7;
        Special.ByteBuffer bb = Special.ByteBuffer.Wrap(input);
        bb.Position = ix;
        Special.LongBuffer b = bb.Order(ByteOrder.LittleEndian).AsLongBuffer();
        long[] longInput = new long[(input.Length - ix) / sizeof(long) ];
        b.Get(longInput, 0, longInput.Length);
        checksum.Update(input, 0, ix);
        for (int i = 0; i < longInput.Length; i++)
        {
            checksum.UpdateLong(longInput[i]);
        }

        checksum.Update(input, input.Length - remaining, remaining);
        CheckChecksumValueAndReset(expected, checksum);
        checksum.Update(input, 0, ix);
        checksum.UpdateLongs(longInput, 0, longInput.Length);
        checksum.Update(input, input.Length - remaining, remaining);
        CheckChecksumValueAndReset(expected, checksum);
        int iterations = AtLeast(10);
        for (int ite = 0; ite < iterations; ite++)
        {
            int len0 = Random().NextInt(longInput.Length / 2);
            checksum.Update(input, 0, ix);
            checksum.UpdateLongs(longInput, 0, len0);
            checksum.UpdateLongs(longInput, len0, longInput.Length - len0);
            checksum.Update(input, input.Length - remaining, remaining);
            CheckChecksumValueAndReset(expected, checksum);
            checksum.Update(input, 0, ix);
            checksum.UpdateLongs(longInput, 0, len0);
            int len1 = Random().NextInt(longInput.Length / 4);
            for (int i = 0; i < len1; i++)
            {
                checksum.UpdateLong(longInput[len0 + i]);
            }

            checksum.UpdateLongs(longInput, len0 + len1, longInput.Length - len1 - len0);
            checksum.Update(input, input.Length - remaining, remaining);
            CheckChecksumValueAndReset(expected, checksum);
            checksum.Update(input, 0, ix);
            checksum.UpdateLongs(longInput, 0, len0);
            checksum.Update(input, ix + len0 * sizeof(long) , input.Length - len0 * sizeof(long)  - ix);
            CheckChecksumValueAndReset(expected, checksum);
        }
    }

    private void CheckChecksumValueAndReset(long expected, Checksum checksum)
    {
        AssertEquals(expected, checksum.GetValue());
        checksum.Reset();
    }
}