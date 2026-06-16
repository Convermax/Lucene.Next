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

namespace Lucene.Analysis.In;
internal class IndicNormalizer
{
    private class ScriptData
    {
        internal readonly int flag;
        internal readonly int @base;
        internal Lucene.Util.BitSet decompMask;
        internal ScriptData(int flag, int @base)
        {
            this.flag = flag;
            this.@base = @base;
        }
    }

    private static readonly IdentityHashMap<Character.UnicodeBlock, ScriptData> scripts = new IdentityHashMap(9);
    private static int Flag(Character.UnicodeBlock ub)
    {
        return scripts[ub].flag;
    }

    static IndicNormalizer()
    {
        scripts.Put(DEVANAGARI, new ScriptData(1, 0x0900));
        scripts.Put(BENGALI, new ScriptData(2, 0x0980));
        scripts.Put(GURMUKHI, new ScriptData(4, 0x0A00));
        scripts.Put(GUJARATI, new ScriptData(8, 0x0A80));
        scripts.Put(ORIYA, new ScriptData(16, 0x0B00));
        scripts.Put(TAMIL, new ScriptData(32, 0x0B80));
        scripts.Put(TELUGU, new ScriptData(64, 0x0C00));
        scripts.Put(KANNADA, new ScriptData(128, 0x0C80));
        scripts.Put(MALAYALAM, new ScriptData(256, 0x0D00));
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
    private static readonly int[][] decompositions = new[]
    {
        new[]
        {
            0x05,
            0x3E,
            0x45,
            0x11,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x3E,
            0x46,
            0x12,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x05,
            0x3E,
            0x47,
            0x13,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x3E,
            0x48,
            0x14,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x3E,
            -1,
            0x06,
            Flag(DEVANAGARI) | Flag(BENGALI) | Flag(GURMUKHI) | Flag(GUJARATI) | Flag(ORIYA)
        },
        new[]
        {
            0x05,
            0x45,
            -1,
            0x72,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x05,
            0x45,
            -1,
            0x0D,
            Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x46,
            -1,
            0x04,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x05,
            0x47,
            -1,
            0x0F,
            Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x48,
            -1,
            0x10,
            Flag(GURMUKHI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x49,
            -1,
            0x11,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x4A,
            -1,
            0x12,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x05,
            0x4B,
            -1,
            0x13,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x05,
            0x4C,
            -1,
            0x14,
            Flag(DEVANAGARI) | Flag(GURMUKHI) | Flag(GUJARATI)
        },
        new[]
        {
            0x06,
            0x45,
            -1,
            0x11,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x06,
            0x46,
            -1,
            0x12,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x06,
            0x47,
            -1,
            0x13,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x06,
            0x48,
            -1,
            0x14,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x07,
            0x57,
            -1,
            0x08,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x09,
            0x41,
            -1,
            0x0A,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x09,
            0x57,
            -1,
            0x0A,
            Flag(TAMIL) | Flag(MALAYALAM)
        },
        new[]
        {
            0x0E,
            0x46,
            -1,
            0x10,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x0F,
            0x45,
            -1,
            0x0D,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x0F,
            0x46,
            -1,
            0x0E,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x0F,
            0x47,
            -1,
            0x10,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x0F,
            0x57,
            -1,
            0x10,
            Flag(ORIYA)
        },
        new[]
        {
            0x12,
            0x3E,
            -1,
            0x13,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x12,
            0x4C,
            -1,
            0x14,
            Flag(TELUGU) | Flag(KANNADA)
        },
        new[]
        {
            0x12,
            0x55,
            -1,
            0x13,
            Flag(TELUGU)
        },
        new[]
        {
            0x12,
            0x57,
            -1,
            0x14,
            Flag(TAMIL) | Flag(MALAYALAM)
        },
        new[]
        {
            0x13,
            0x57,
            -1,
            0x14,
            Flag(ORIYA)
        },
        new[]
        {
            0x15,
            0x3C,
            -1,
            0x58,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x16,
            0x3C,
            -1,
            0x59,
            Flag(DEVANAGARI) | Flag(GURMUKHI)
        },
        new[]
        {
            0x17,
            0x3C,
            -1,
            0x5A,
            Flag(DEVANAGARI) | Flag(GURMUKHI)
        },
        new[]
        {
            0x1C,
            0x3C,
            -1,
            0x5B,
            Flag(DEVANAGARI) | Flag(GURMUKHI)
        },
        new[]
        {
            0x21,
            0x3C,
            -1,
            0x5C,
            Flag(DEVANAGARI) | Flag(BENGALI) | Flag(ORIYA)
        },
        new[]
        {
            0x22,
            0x3C,
            -1,
            0x5D,
            Flag(DEVANAGARI) | Flag(BENGALI) | Flag(ORIYA)
        },
        new[]
        {
            0x23,
            0x4D,
            0xFF,
            0x7A,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x24,
            0x4D,
            0xFF,
            0x4E,
            Flag(BENGALI)
        },
        new[]
        {
            0x28,
            0x3C,
            -1,
            0x29,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x28,
            0x4D,
            0xFF,
            0x7B,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x2B,
            0x3C,
            -1,
            0x5E,
            Flag(DEVANAGARI) | Flag(GURMUKHI)
        },
        new[]
        {
            0x2F,
            0x3C,
            -1,
            0x5F,
            Flag(DEVANAGARI) | Flag(BENGALI)
        },
        new[]
        {
            0x2C,
            0x41,
            0x41,
            0x0B,
            Flag(TELUGU)
        },
        new[]
        {
            0x30,
            0x3C,
            -1,
            0x31,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x30,
            0x4D,
            0xFF,
            0x7C,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x32,
            0x4D,
            0xFF,
            0x7D,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x33,
            0x3C,
            -1,
            0x34,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x33,
            0x4D,
            0xFF,
            0x7E,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x35,
            0x41,
            -1,
            0x2E,
            Flag(TELUGU)
        },
        new[]
        {
            0x3E,
            0x45,
            -1,
            0x49,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x3E,
            0x46,
            -1,
            0x4A,
            Flag(DEVANAGARI)
        },
        new[]
        {
            0x3E,
            0x47,
            -1,
            0x4B,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x3E,
            0x48,
            -1,
            0x4C,
            Flag(DEVANAGARI) | Flag(GUJARATI)
        },
        new[]
        {
            0x3F,
            0x55,
            -1,
            0x40,
            Flag(KANNADA)
        },
        new[]
        {
            0x41,
            0x41,
            -1,
            0x42,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x46,
            0x3E,
            -1,
            0x4A,
            Flag(TAMIL) | Flag(MALAYALAM)
        },
        new[]
        {
            0x46,
            0x42,
            0x55,
            0x4B,
            Flag(KANNADA)
        },
        new[]
        {
            0x46,
            0x42,
            -1,
            0x4A,
            Flag(KANNADA)
        },
        new[]
        {
            0x46,
            0x46,
            -1,
            0x48,
            Flag(MALAYALAM)
        },
        new[]
        {
            0x46,
            0x55,
            -1,
            0x47,
            Flag(TELUGU) | Flag(KANNADA)
        },
        new[]
        {
            0x46,
            0x56,
            -1,
            0x48,
            Flag(TELUGU) | Flag(KANNADA)
        },
        new[]
        {
            0x46,
            0x57,
            -1,
            0x4C,
            Flag(TAMIL) | Flag(MALAYALAM)
        },
        new[]
        {
            0x47,
            0x3E,
            -1,
            0x4B,
            Flag(BENGALI) | Flag(ORIYA) | Flag(TAMIL) | Flag(MALAYALAM)
        },
        new[]
        {
            0x47,
            0x57,
            -1,
            0x4C,
            Flag(BENGALI) | Flag(ORIYA)
        },
        new[]
        {
            0x4A,
            0x55,
            -1,
            0x4B,
            Flag(KANNADA)
        },
        new[]
        {
            0x72,
            0x3F,
            -1,
            0x07,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x72,
            0x40,
            -1,
            0x08,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x72,
            0x47,
            -1,
            0x0F,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x73,
            0x41,
            -1,
            0x09,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x73,
            0x42,
            -1,
            0x0A,
            Flag(GURMUKHI)
        },
        new[]
        {
            0x73,
            0x4B,
            -1,
            0x13,
            Flag(GURMUKHI)
        }
    };
    static IndicNormalizer()
    {
        foreach (ScriptData sd in scripts.Values())
        {
            sd.decompMask = new Lucene.Util.BitSet(0x7F);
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
            Character.UnicodeBlock block = Character.UnicodeBlock.Of(text[i]);
            ScriptData sd = scripts[block];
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
    private int Compose(int ch0, Character.UnicodeBlock block0, ScriptData sd, char[] text, int pos, int len)
    {
        if (pos + 1 >= len)
            /* need at least 2 chars! */
            return len;
        int ch1 = text[pos + 1] - sd.@base;
        Character.UnicodeBlock block1 = Character.UnicodeBlock.Of(text[pos + 1]);
        if (block1 != block0)
            /* needs to be the same writing system */
            return len;
        int ch2 = -1;
        if (pos + 2 < len)
        {
            ch2 = text[pos + 2] - sd.@base;
            Character.UnicodeBlock block2 = Character.UnicodeBlock.Of(text[pos + 2]);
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