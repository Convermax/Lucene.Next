using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Util.Packed;
public sealed class PackedDataOutput
{
    internal readonly Org.Apache.Lucene.Store.DataOutput @out;
    internal long current;
    internal int remainingBits;
    /// <summary>
    /// Create a new instance that wraps <code>out</code>.
    /// </summary>
    public PackedDataOutput(Org.Apache.Lucene.Store.DataOutput @out)
    {
        this.@out = @out;
        current = 0;
        remainingBits = 8;
    }

    /// <summary>
    /// Write a value using exactly <code>bitsPerValue</code> bits.
    /// </summary>
    public void WriteLong(long value, int bitsPerValue)
    {
        if (!(bitsPerValue == 64 || (value >= 0 && value <= PackedInts.MaxValue(bitsPerValue))))
            Debug.Fail("bitsPerValue==64||(value>=0&&value<=PackedInts.MaxValue(bitsPerValue))");
        while (bitsPerValue > 0)
        {
            if (remainingBits == 0)
            {
                @out.WriteByte((byte)(current));
                current = 0L;
                remainingBits = 8;
            }

            int bits = Math.Min(remainingBits, bitsPerValue);
            current = current | (((value >>> (bitsPerValue - bits)) & ((1L << bits) - 1)) << (remainingBits - bits));
            bitsPerValue -= bits;
            remainingBits -= bits;
        }
    }

    /// <summary>
    /// Flush pending bits to the underlying {@link DataOutput}.
    /// </summary>
    public void Flush()
    {
        if (remainingBits < 8)
        {
            @out.WriteByte((byte)(current));
        }

        remainingBits = 8;
        current = 0L;
    }
}