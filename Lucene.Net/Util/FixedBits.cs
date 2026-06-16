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

namespace Lucene.Util;
internal sealed class FixedBits : Bits
{
    internal readonly FixedBitSet bitSet;
    internal FixedBits(long[] bits, int length)
    {
        this.bitSet = new FixedBitSet(bits, length);
    }

    public bool Get(int index)
    {
        return bitSet[index];
    }

    public void ApplyMask(FixedBitSet dest, int offset)
    {
        bitSet.ApplyMask(dest, offset);
    }

    public int Length()
    {
        return bitSet.Length();
    }
}