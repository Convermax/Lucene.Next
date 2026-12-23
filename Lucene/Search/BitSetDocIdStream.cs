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

namespace Lucene.Search;
internal sealed class BitSetDocIdStream : DocIdStream
{
    private readonly FixedBitSet bitSet;
    private readonly int offset, max;
    private int upTo;
    internal BitSetDocIdStream(FixedBitSet bitSet, int offset)
    {
        this.bitSet = bitSet;
        this.offset = offset;
        upTo = offset;
        max = MathUtil.UnsignedMin(int.MaxValue, offset + bitSet.Length());
    }

    public override bool MayHaveRemaining()
    {
        return upTo < max;
    }

    public override void ForEach(int upTo, IOIntConsumer consumer)
    {
        if (upTo > this.upTo)
        {
            upTo = Math.Min(upTo, max);
            bitSet.ForEach(this.upTo - offset, upTo - offset, offset, consumer);
            this.upTo = upTo;
        }
    }

    public override int Count(int upTo)
    {
        if (upTo > this.upTo)
        {
            upTo = Math.Min(upTo, max);
            int count = bitSet.Cardinality(this.upTo - offset, upTo - offset);
            this.upTo = upTo;
            return count;
        }
        else
        {
            return 0;
        }
    }

    public override int IntoArray(int upTo, int[] array)
    {
        if (upTo > this.upTo)
        {
            upTo = Math.Min(upTo, max);
            int count = bitSet.IntoArray(this.upTo - offset, upTo - offset, offset, array);
            if (count == array.Length)
            {
                // The whole range of doc IDs may not have been copied
                upTo = array[array.Length - 1] + 1;
            }

            this.upTo = upTo;
            return count;
        }

        return 0;
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        if (upTo > this.upTo)
        {
            int actualUpTo = Math.Min(upTo, max);
            actualUpTo = MathUtil.UnsignedMin(actualUpTo, offset + bitSet.Length());
            FixedBitSet.OrRange(this.bitSet, this.upTo - this.offset, bitSet, this.upTo - offset, actualUpTo - this.upTo);
            this.upTo = actualUpTo;
        }

        base.IntoBitSet(upTo, bitSet, offset);
    }
}