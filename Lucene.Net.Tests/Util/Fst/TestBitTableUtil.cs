using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util.Fst;
public class TestBitTableUtil : LuceneTestCase
{
    public virtual void TestNextBitSet()
    {
        int numIterations = AtLeast(1000);
        for (int i = 0; i < numIterations; i++)
        {
            byte[] bits = BuildRandomBits();
            int numBytes = bits.Length - 1;
            int numBits = numBytes * (sizeof(byte) * 8);
            // Verify nextBitSet with countBitsUpTo for all bit indexes.
            for (int bitIndex = -1; bitIndex < numBits; bitIndex++)
            {
                int nextIndex = BitTableUtil.NextBitSet(bitIndex, numBytes, Reader(bits));
                if (nextIndex == -1)
                {
                    AssertEquals("No next bit set, so expected no bit count diff" + " (i=" + i + " bitIndex=" + bitIndex + ")", BitTableUtil.CountBitsUpTo(bitIndex + 1, Reader(bits)), BitTableUtil.CountBits(numBytes, Reader(bits)));
                }
                else
                {
                    AssertTrue("Expected next bit set at nextIndex=" + nextIndex + " (i=" + i + " bitIndex=" + bitIndex + ")", BitTableUtil.IsBitSet(nextIndex, Reader(bits)));
                    AssertEquals("Next bit set at nextIndex=" + nextIndex + " so expected bit count diff of 1" + " (i=" + i + " bitIndex=" + bitIndex + ")", BitTableUtil.CountBitsUpTo(bitIndex + 1, Reader(bits)) + 1, BitTableUtil.CountBitsUpTo(nextIndex + 1, Reader(bits)));
                }
            }
        }
    }

    public virtual void TestPreviousBitSet()
    {
        int numIterations = AtLeast(1000);
        for (int i = 0; i < numIterations; i++)
        {
            byte[] bits = BuildRandomBits();
            int numBytes = bits.Length - 1;
            int numBits = numBytes * (sizeof(byte) * 8);
            // Verify previousBitSet with countBitsUpTo for all bit indexes.
            for (int bitIndex = 0; bitIndex <= numBits; bitIndex++)
            {
                int previousIndex = BitTableUtil.PreviousBitSet(bitIndex, Reader(bits));
                if (previousIndex == -1)
                {
                    AssertEquals("No previous bit set, so expected bit count 0" + " (i=" + i + " bitIndex=" + bitIndex + ")", 0, BitTableUtil.CountBitsUpTo(bitIndex, Reader(bits)));
                }
                else
                {
                    AssertTrue("Expected previous bit set at previousIndex=" + previousIndex + " (i=" + i + " bitIndex=" + bitIndex + ")", BitTableUtil.IsBitSet(previousIndex, Reader(bits)));
                    int bitCount = BitTableUtil.CountBitsUpTo(Math.Min(bitIndex + 1, numBits), Reader(bits));
                    int expectedPreviousBitCount = bitIndex < numBits && BitTableUtil.IsBitSet(bitIndex, Reader(bits)) ? bitCount - 1 : bitCount;
                    AssertEquals("Previous bit set at previousIndex=" + previousIndex + " with current bitCount=" + bitCount + " so expected previousBitCount=" + expectedPreviousBitCount + " (i=" + i + " bitIndex=" + bitIndex + ")", expectedPreviousBitCount, BitTableUtil.CountBitsUpTo(previousIndex + 1, Reader(bits)));
                }
            }
        }
    }

    private byte[] BuildRandomBits()
    {
        byte[] bits = new byte[Random().NextInt(24) + 2];
        for (int i = 0; i < bits.Length; i++)
        {
            // Bias towards zeros which require special logic.
            bits[i] = Random().NextInt(4) == 0 ? 0 : (byte)(Random().NextInt());
        }

        return bits;
    }

    private static FST.BytesReader Reader(byte[] bits)
    {
        return new ByteArrayBytesReader(bits);
    }

    private class ByteArrayBytesReader : FST.BytesReader
    {
        private readonly byte[] bits;
        private int position;
        internal ByteArrayBytesReader(byte[] bits)
        {
            this.bits = bits;
        }

        public override long GetPosition()
        {
            return position;
        }

        public override void SetPosition(long pos)
        {
            position = (int)(pos);
        }

        public override byte ReadByte()
        {
            return bits[position++];
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            throw new NotSupportedException();
        }

        public override void SkipBytes(long numBytes)
        {
            position += numBytes;
        }
    }
}