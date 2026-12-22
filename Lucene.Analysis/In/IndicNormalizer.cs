using static Lucene.Analysis.Util.StemmerUtil;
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
using System.Text.Unicode;
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.In;
using static System.Text.Unicode.UnicodeRanges;
internal class IndicNormalizer
{
    private class ScriptData
    {
        internal readonly int flag;
        internal readonly int @base;
        internal System.BitSet decompMask;
        internal ScriptData(int flag, int @base)
        {
            this.flag = flag;
            this.@base = @base;
        }
    }

    private static readonly IdentityHashMap<UnicodeRange, ScriptData> scripts = new IdentityHashMap<UnicodeRange, ScriptData>(9);
    private static int Flag(UnicodeRange ub)
    {
        return scripts[ub].flag;
    }

    static IndicNormalizer()
    {
        scripts.Put(Devanagari, new ScriptData(1, 0x0900));
        scripts.Put(Bengali, new ScriptData(2, 0x0980));
        scripts.Put(Gurmukhi, new ScriptData(4, 0x0A00));
        scripts.Put(Gujarati, new ScriptData(8, 0x0A80));
        scripts.Put(Oriya, new ScriptData(16, 0x0B00));
        scripts.Put(Tamil, new ScriptData(32, 0x0B80));
        scripts.Put(Telugu, new ScriptData(64, 0x0C00));
        scripts.Put(Kannada, new ScriptData(128, 0x0C80));
        scripts.Put(Malayalam, new ScriptData(256, 0x0D00));
        decompositions = BuildDecompositions();
        foreach (ScriptData sd in scripts.Values())
        {
            sd.decompMask = new System.BitSet(0x7F);
            for (int i = 0; i < decompositions.Length; i++)
            {
                int ch = decompositions[i][0];
                int flags = decompositions[i][4];
                if ((flags & sd.flag) != 0)
                    sd.decompMask.Set(ch);
            }
        }
    }

    /// <summary>
    /// Decompositions according to Unicode 5.2, and http://ldc.upenn.edu/myl/IndianScriptsUnicode.html
    /// 
    /// <p>Most of these are not handled by unicode normalization anyway.
    /// 
    /// <p>The numbers here represent offsets into the respective codepages, with -1 representing null
    /// and 0xFF representing zero-width joiner.
    /// 
    /// <p>the columns are: ch1, ch2, ch3, res, flags ch1, ch2, and ch3 are the decomposition res is
    /// the composition, and flags are the scripts to which it applies.
    /// </summary>
    private static readonly int[][] decompositions;
    private static int[][] BuildDecompositions() => new[]
    {
        new[]
        {
            0x05,
            0x3E,
            0x45,
            0x11,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x3E,
            0x46,
            0x12,
            Flag(Devanagari)
        },
        new[]
        {
            0x05,
            0x3E,
            0x47,
            0x13,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x3E,
            0x48,
            0x14,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x3E,
            -1,
            0x06,
            Flag(Devanagari) | Flag(Bengali) | Flag(Gurmukhi) | Flag(Gujarati) | Flag(Oriya)
        },
        new[]
        {
            0x05,
            0x45,
            -1,
            0x72,
            Flag(Devanagari)
        },
        new[]
        {
            0x05,
            0x45,
            -1,
            0x0D,
            Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x46,
            -1,
            0x04,
            Flag(Devanagari)
        },
        new[]
        {
            0x05,
            0x47,
            -1,
            0x0F,
            Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x48,
            -1,
            0x10,
            Flag(Gurmukhi) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x49,
            -1,
            0x11,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x4A,
            -1,
            0x12,
            Flag(Devanagari)
        },
        new[]
        {
            0x05,
            0x4B,
            -1,
            0x13,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x05,
            0x4C,
            -1,
            0x14,
            Flag(Devanagari) | Flag(Gurmukhi) | Flag(Gujarati)
        },
        new[]
        {
            0x06,
            0x45,
            -1,
            0x11,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x06,
            0x46,
            -1,
            0x12,
            Flag(Devanagari)
        },
        new[]
        {
            0x06,
            0x47,
            -1,
            0x13,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x06,
            0x48,
            -1,
            0x14,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x07,
            0x57,
            -1,
            0x08,
            Flag(Malayalam)
        },
        new[]
        {
            0x09,
            0x41,
            -1,
            0x0A,
            Flag(Devanagari)
        },
        new[]
        {
            0x09,
            0x57,
            -1,
            0x0A,
            Flag(Tamil) | Flag(Malayalam)
        },
        new[]
        {
            0x0E,
            0x46,
            -1,
            0x10,
            Flag(Malayalam)
        },
        new[]
        {
            0x0F,
            0x45,
            -1,
            0x0D,
            Flag(Devanagari)
        },
        new[]
        {
            0x0F,
            0x46,
            -1,
            0x0E,
            Flag(Devanagari)
        },
        new[]
        {
            0x0F,
            0x47,
            -1,
            0x10,
            Flag(Devanagari)
        },
        new[]
        {
            0x0F,
            0x57,
            -1,
            0x10,
            Flag(Oriya)
        },
        new[]
        {
            0x12,
            0x3E,
            -1,
            0x13,
            Flag(Malayalam)
        },
        new[]
        {
            0x12,
            0x4C,
            -1,
            0x14,
            Flag(Telugu) | Flag(Kannada)
        },
        new[]
        {
            0x12,
            0x55,
            -1,
            0x13,
            Flag(Telugu)
        },
        new[]
        {
            0x12,
            0x57,
            -1,
            0x14,
            Flag(Tamil) | Flag(Malayalam)
        },
        new[]
        {
            0x13,
            0x57,
            -1,
            0x14,
            Flag(Oriya)
        },
        new[]
        {
            0x15,
            0x3C,
            -1,
            0x58,
            Flag(Devanagari)
        },
        new[]
        {
            0x16,
            0x3C,
            -1,
            0x59,
            Flag(Devanagari) | Flag(Gurmukhi)
        },
        new[]
        {
            0x17,
            0x3C,
            -1,
            0x5A,
            Flag(Devanagari) | Flag(Gurmukhi)
        },
        new[]
        {
            0x1C,
            0x3C,
            -1,
            0x5B,
            Flag(Devanagari) | Flag(Gurmukhi)
        },
        new[]
        {
            0x21,
            0x3C,
            -1,
            0x5C,
            Flag(Devanagari) | Flag(Bengali) | Flag(Oriya)
        },
        new[]
        {
            0x22,
            0x3C,
            -1,
            0x5D,
            Flag(Devanagari) | Flag(Bengali) | Flag(Oriya)
        },
        new[]
        {
            0x23,
            0x4D,
            0xFF,
            0x7A,
            Flag(Malayalam)
        },
        new[]
        {
            0x24,
            0x4D,
            0xFF,
            0x4E,
            Flag(Bengali)
        },
        new[]
        {
            0x28,
            0x3C,
            -1,
            0x29,
            Flag(Devanagari)
        },
        new[]
        {
            0x28,
            0x4D,
            0xFF,
            0x7B,
            Flag(Malayalam)
        },
        new[]
        {
            0x2B,
            0x3C,
            -1,
            0x5E,
            Flag(Devanagari) | Flag(Gurmukhi)
        },
        new[]
        {
            0x2F,
            0x3C,
            -1,
            0x5F,
            Flag(Devanagari) | Flag(Bengali)
        },
        new[]
        {
            0x2C,
            0x41,
            0x41,
            0x0B,
            Flag(Telugu)
        },
        new[]
        {
            0x30,
            0x3C,
            -1,
            0x31,
            Flag(Devanagari)
        },
        new[]
        {
            0x30,
            0x4D,
            0xFF,
            0x7C,
            Flag(Malayalam)
        },
        new[]
        {
            0x32,
            0x4D,
            0xFF,
            0x7D,
            Flag(Malayalam)
        },
        new[]
        {
            0x33,
            0x3C,
            -1,
            0x34,
            Flag(Devanagari)
        },
        new[]
        {
            0x33,
            0x4D,
            0xFF,
            0x7E,
            Flag(Malayalam)
        },
        new[]
        {
            0x35,
            0x41,
            -1,
            0x2E,
            Flag(Telugu)
        },
        new[]
        {
            0x3E,
            0x45,
            -1,
            0x49,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x3E,
            0x46,
            -1,
            0x4A,
            Flag(Devanagari)
        },
        new[]
        {
            0x3E,
            0x47,
            -1,
            0x4B,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x3E,
            0x48,
            -1,
            0x4C,
            Flag(Devanagari) | Flag(Gujarati)
        },
        new[]
        {
            0x3F,
            0x55,
            -1,
            0x40,
            Flag(Kannada)
        },
        new[]
        {
            0x41,
            0x41,
            -1,
            0x42,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x46,
            0x3E,
            -1,
            0x4A,
            Flag(Tamil) | Flag(Malayalam)
        },
        new[]
        {
            0x46,
            0x42,
            0x55,
            0x4B,
            Flag(Kannada)
        },
        new[]
        {
            0x46,
            0x42,
            -1,
            0x4A,
            Flag(Kannada)
        },
        new[]
        {
            0x46,
            0x46,
            -1,
            0x48,
            Flag(Malayalam)
        },
        new[]
        {
            0x46,
            0x55,
            -1,
            0x47,
            Flag(Telugu) | Flag(Kannada)
        },
        new[]
        {
            0x46,
            0x56,
            -1,
            0x48,
            Flag(Telugu) | Flag(Kannada)
        },
        new[]
        {
            0x46,
            0x57,
            -1,
            0x4C,
            Flag(Tamil) | Flag(Malayalam)
        },
        new[]
        {
            0x47,
            0x3E,
            -1,
            0x4B,
            Flag(Bengali) | Flag(Oriya) | Flag(Tamil) | Flag(Malayalam)
        },
        new[]
        {
            0x47,
            0x57,
            -1,
            0x4C,
            Flag(Bengali) | Flag(Oriya)
        },
        new[]
        {
            0x4A,
            0x55,
            -1,
            0x4B,
            Flag(Kannada)
        },
        new[]
        {
            0x72,
            0x3F,
            -1,
            0x07,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x72,
            0x40,
            -1,
            0x08,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x72,
            0x47,
            -1,
            0x0F,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x73,
            0x41,
            -1,
            0x09,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x73,
            0x42,
            -1,
            0x0A,
            Flag(Gurmukhi)
        },
        new[]
        {
            0x73,
            0x4B,
            -1,
            0x13,
            Flag(Gurmukhi)
        }
    };
 

    /// <summary>
    /// Normalizes input text, and returns the new length. The length will always be less than or equal
    /// to the existing length.
    /// </summary>
    /// <param name = "text">input text</param>
    /// <param name = "len">valid length</param>
    /// <returns>normalized length</returns>
    internal virtual int Normalize(char[] text, int len)
    {
        for (int i = 0; i < len; i++)
        {
            UnicodeRange block = UnicodeBlock.Of(text[i]);
            ScriptData sd = block == null ? null : scripts.GetValueOrDefault(block);
            if (sd != null)
            {
                int ch = text[i] - sd.@base;
                if (sd.decompMask[ch])
                    len = Compose(ch, block, sd, text, i, len);
            }
        }

        return len;
    }

    /// <summary>
    /// Compose into standard form any compositions in the decompositions table.
    /// </summary>
    private int Compose(int ch0, UnicodeRange block0, ScriptData sd, char[] text, int pos, int len)
    {
        if (pos + 1 >= len)
            /* need at least 2 chars! */
            return len;
        int ch1 = text[pos + 1] - sd.@base;
        UnicodeRange block1 = UnicodeBlock.Of(text[pos + 1]);
        if (block1 != block0)
            /* needs to be the same writing system */
            return len;
        int ch2 = -1;
        if (pos + 2 < len)
        {
            ch2 = text[pos + 2] - sd.@base;
            UnicodeRange block2 = UnicodeBlock.Of(text[pos + 2]);
            if (text[pos + 2] == '‍')
                ch2 = 0xFF;
            else if (block2 != block1)
                ch2 = -1;
        }

        for (int i = 0; i < decompositions.Length; i++)
            if (decompositions[i][0] == ch0 && (decompositions[i][4] & sd.flag) != 0)
            {
                if (decompositions[i][1] == ch1 && (decompositions[i][2] < 0 || decompositions[i][2] == ch2))
                {
                    text[pos] = (char)((sd.@base + decompositions[i][3]));
                    len = Delete(text, pos + 1, len);
                    if (decompositions[i][2] >= 0)
                        len = Delete(text, pos + 1, len);
                    return len;
                }
            }

        return len;
    }
}