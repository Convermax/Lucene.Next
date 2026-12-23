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
internal sealed class RangeDocIdStream : DocIdStream
{
    private int upTo;
    private readonly int max;
    internal RangeDocIdStream(int min, int max)
    {
        if (min >= max)
        {
            throw new ArgumentException("min = " + min + " >= max = " + max);
        }

        this.upTo = min;
        this.max = max;
    }

    private RangeDocIdStream(RangeDocIdStream other)
    {
        // Doesn't go through the public constructor, which rejects empty ranges, so that exhausted
        // streams can be forked too.
        this.upTo = other.upTo;
        this.max = other.max;
    }

    public override DocIdStream Fork()
    {
        return new RangeDocIdStream(this);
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
            for (int doc = this.upTo; doc < upTo; ++doc)
            {
                consumer(doc);
            }

            this.upTo = upTo;
        }
    }

    public override int Count(int upTo)
    {
        if (upTo > this.upTo)
        {
            upTo = Math.Min(upTo, max);
            int count = upTo - this.upTo;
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
        int start = this.upTo;
        upTo = Math.Min(upTo, max);
        upTo = MathUtil.UnsignedMin(upTo, start + array.Length);
        if (upTo > start)
        {
            for (int doc = start; doc < upTo; ++doc)
            {
                array[doc - start] = doc;
            }

            this.upTo = upTo;
            return upTo - start;
        }

        return 0;
    }
}