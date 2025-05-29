using static Org.Apache.Lucene.Util.BitUtil;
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
public sealed class BlockPackedWriter : AbstractBlockPackedWriter
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a power of 2</param>
    public BlockPackedWriter(Org.Apache.Lucene.Store.DataOutput @out, int blockSize) : base(@out, blockSize)
    {
    }

    protected override void Flush()
    {
        if (!(off > 0))
            Debug.Fail("off>0");
        long min = long.MaxValue, max = long.MinValue;
        for (int i = 0; i < off; ++i)
        {
            min = Math.Min(values[i], min);
            max = Math.Max(values[i], max);
        }

        long delta = max - min;
        int bitsRequired = delta == 0 ? 0 : PackedInts.UnsignedBitsRequired(delta);
        if (bitsRequired == 64)
        {
            // no need to delta-encode
            min = 0L;
        }
        else if (min > 0L)
        {
            // make min as small as possible so that writeVLong requires fewer bytes
            min = Math.Max(0L, max - PackedInts.MaxValue(bitsRequired));
        }

        int token = (bitsRequired << BPV_SHIFT) | (min == 0 ? MIN_VALUE_EQUALS_0 : 0);
        @out.WriteByte((byte)(token));
        if (min != 0)
        {
            WriteVLong(@out, ZigZagEncode(min) - 1);
        }

        if (bitsRequired > 0)
        {
            if (min != 0)
            {
                for (int i = 0; i < off; ++i)
                {
                    values[i] -= min;
                }
            }

            WriteValues(bitsRequired);
        }

        off = 0;
    }
}