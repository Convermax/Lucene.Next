using Lucene.Store;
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

namespace Lucene.Util.Packed;
internal class DirectPackedReader : PackedInts.ReaderImpl
{
    internal readonly IndexInput @in;
    internal readonly int bitsPerValue;
    internal readonly long startPointer;
    internal readonly long valueMask;
    internal DirectPackedReader(int bitsPerValue, int valueCount, IndexInput @in) : base(valueCount)
    {
        this.@in = @in;
        this.bitsPerValue = bitsPerValue;
        startPointer = @in.GetFilePointer();
        if (bitsPerValue == 64)
        {
            valueMask = -1L;
        }
        else
        {
            valueMask = (1L << bitsPerValue) - 1;
        }
    }

    public override long Get(int index)
    {
        long majorBitPos = (long)(index) * bitsPerValue;
        long elementPos = majorBitPos >>> 3;
        try
        {
            @in.Seek(startPointer + elementPos);
            int bitPos = (int)((majorBitPos & 7));
            // round up bits to a multiple of 8 to find total bytes needed to read
            int roundedBits = ((bitPos + bitsPerValue + 7) & ~7);
            // the number of extra bits read at the end to shift out
            int shiftRightBits = roundedBits - bitPos - bitsPerValue;
            long rawValue;
            switch (roundedBits >>> 3)
            {
                case 1:
                    rawValue = @in.ReadByte();
                    break;
                case 2:
                    rawValue = @in.ReadShort();
                    break;
                case 3:
                    rawValue = ((long)(@in.ReadShort()) << 8) | (@in.ReadByte() & 0xFFL);
                    break;
                case 4:
                    rawValue = @in.ReadInt();
                    break;
                case 5:
                    rawValue = ((long)(@in.ReadInt()) << 8) | (@in.ReadByte() & 0xFFL);
                    break;
                case 6:
                    rawValue = ((long)(@in.ReadInt()) << 16) | (@in.ReadShort() & 0xFFFFL);
                    break;
                case 7:
                    rawValue = ((long)(@in.ReadInt()) << 24) | ((@in.ReadShort() & 0xFFFFL) << 8) | (@in.ReadByte() & 0xFFL);
                    break;
                case 8:
                    rawValue = @in.ReadLong();
                    break;
                case 9:
                    // We must be very careful not to shift out relevant bits. So we account for right shift
                    // we would normally do on return here, and reset it.
                    rawValue = (@in.ReadLong() << (8 - shiftRightBits)) | ((@in.ReadByte() & 0xFFL) >>> shiftRightBits);
                    shiftRightBits = 0;
                    break;
                default:
                    throw new InvalidOperationException("bitsPerValue too large: " + bitsPerValue);
                    break;
            }

            return (rawValue >>> shiftRightBits) & valueMask;
        }
        catch (System.IO.IOException ioe)
        {
            throw new Exception(nameof(IOException), ioe);
        }
    }

    public override long RamBytesUsed()
    {
        return 0;
    }
}