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

namespace Org.Apache.Lucene.Util;
internal sealed class FixedBits : Bits
{
    internal readonly long[] bits;
    internal readonly int length;
    internal FixedBits(long[] bits, int length)
    {
        this.bits = bits;
        this.length = length;
    }

    public bool Get(int index)
    {
        if (!(index >= 0 && index < length))
            Debug.Fail("index=" + index + ", numBits=" + length);
        // div 64
        int i = index >> 6;
        // signed shift will keep a negative index and force an
        // array-index-out-of-bounds-exception, removing the need for an explicit check.
        long bitmask = 1L << index;
        return (bits[i] & bitmask) != 0;
    }

    public int Length()
    {
        return length;
    }
}