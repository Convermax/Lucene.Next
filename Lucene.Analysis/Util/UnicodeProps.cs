using Lucene.Util;

namespace Lucene.Analysis.Util;

/// <summary>
/// This file contains unicode properties used by various <see cref="CharTokenizer"/>s. The data was
/// generated using ICU4J v79.1.0.0, unicode version: 18.0.0.0.
/// </summary>
public sealed class UnicodeProps
{
    private UnicodeProps()
    {
    }

    /// <summary>
    /// Unicode version that was used to generate this file:
    /// </summary>
    public static readonly string UNICODE_VERSION = "18.0.0.0";
    /// <summary>
    /// Bitset with Unicode WHITESPACE code points.
    /// </summary>
    public static readonly IBits WHITESPACE = CreateBits(0x0009, 0x000A, 0x000B, 0x000C, 0x000D, 0x0020, 0x0085, 0x00A0, 0x1680, 0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200A, 0x2028, 0x2029, 0x202F, 0x205F, 0x3000);
    private static IBits CreateBits(params int[] codepoints)
    {
        int len = codepoints[codepoints.Length - 1] + 1;
        SparseFixedBitSet bitset = new SparseFixedBitSet(len);
        foreach (int i in codepoints)
            bitset.Set(i);
        return new AnonymousBits(len, bitset);
    }

    private sealed class AnonymousBits : IBits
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
