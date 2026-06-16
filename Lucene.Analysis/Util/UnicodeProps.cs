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

namespace Lucene.Analysis.Util;
public sealed class UnicodeProps
{
    private UnicodeProps()
    {
    }

    /// <summary>
    /// Unicode version that was used to generate this file: {@value}
    /// </summary>
    public static readonly string UNICODE_VERSION = "17.0.0.0";
    /// <summary>
    /// Bitset with Unicode WHITESPACE code points.
    /// </summary>
    public static readonly Bits WHITESPACE = CreateBits(0x0009, 0x000A, 0x000B, 0x000C, 0x000D, 0x0020, 0x0085, 0x00A0, 0x1680, 0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200A, 0x2028, 0x2029, 0x202F, 0x205F, 0x3000);
    private static Bits CreateBits(params int[] codepoints)
    {
        int len = codepoints[codepoints.Length - 1] + 1;
        SparseFixedBitSet bitset = new SparseFixedBitSet(len);
        foreach (int i in codepoints)
            bitset.Set(i);
        return new AnonymousBits(len, bitset);
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return index < len && bitset[index];
        }

        public int Length()
        {
            return 0x10FFFF + 1;
        }

        private readonly int len;
        private readonly SparseFixedBitSet bitset;
        public AnonymousBits(int len, SparseFixedBitSet bitset)
        {
            this.len = len;
            this.bitset = bitset;
        }
    }
}