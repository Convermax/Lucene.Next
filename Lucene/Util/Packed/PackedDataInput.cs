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
using System.Globalization;

namespace Lucene.Util.Packed;
public sealed class PackedDataInput
{
    internal readonly Lucene.Store.DataInput @in;
    internal long current;
    internal int remainingBits;
    /// <summary>
    /// Create a new instance that wraps <code>in</code>.
    /// </summary>
    public PackedDataInput(Lucene.Store.DataInput @in)
    {
        this.@in = @in;
        SkipToNextByte();
    }

    /// <summary>
    /// Read the next long using exactly <code>bitsPerValue</code> bits.
    /// </summary>
    public long ReadLong(int bitsPerValue)
    {
        if (Asserts.Enabled && !(bitsPerValue > 0 && bitsPerValue <= 64))
            throw new InvalidOperationException(Convert.ToString(bitsPerValue, CultureInfo.InvariantCulture));
        long r = 0;
        while (bitsPerValue > 0)
        {
            if (remainingBits == 0)
            {
                current = @in.ReadByte() & 0xFF;
                remainingBits = 8;
            }

            int bits = Math.Min(bitsPerValue, remainingBits);
            r = (r << bits) | ((current >>> (remainingBits - bits)) & ((1L << bits) - 1));
            bitsPerValue -= bits;
            remainingBits -= bits;
        }

        return r;
    }

    /// <summary>
    /// If there are pending bits (at most 7), they will be ignored and the next value will be read
    /// starting at the next byte.
    /// </summary>
    public void SkipToNextByte()
    {
        remainingBits = 0;
    }
}