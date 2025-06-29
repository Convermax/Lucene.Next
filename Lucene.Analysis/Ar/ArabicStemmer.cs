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
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Ar;
internal class ArabicStemmer
{
    internal static readonly char ALEF = 'ا';
    internal static readonly char BEH = 'ب';
    internal static readonly char TEH_MARBUTA = 'ة';
    internal static readonly char TEH = 'ت';
    internal static readonly char FEH = 'ف';
    internal static readonly char KAF = 'ك';
    internal static readonly char LAM = 'ل';
    internal static readonly char NOON = 'ن';
    internal static readonly char HEH = 'ه';
    internal static readonly char WAW = 'و';
    internal static readonly char YEH = 'ي';
    internal static readonly char[][] prefixes = new[]
    {
        ("" + ALEF + LAM).ToCharArray(),
        ("" + WAW + ALEF + LAM).ToCharArray(),
        ("" + BEH + ALEF + LAM).ToCharArray(),
        ("" + KAF + ALEF + LAM).ToCharArray(),
        ("" + FEH + ALEF + LAM).ToCharArray(),
        ("" + LAM + LAM).ToCharArray(),
        ("" + WAW).ToCharArray()
    };
    internal static readonly char[][] suffixes = new[]
    {
        ("" + HEH + ALEF).ToCharArray(),
        ("" + ALEF + NOON).ToCharArray(),
        ("" + ALEF + TEH).ToCharArray(),
        ("" + WAW + NOON).ToCharArray(),
        ("" + YEH + NOON).ToCharArray(),
        ("" + YEH + HEH).ToCharArray(),
        ("" + YEH + TEH_MARBUTA).ToCharArray(),
        ("" + HEH).ToCharArray(),
        ("" + TEH_MARBUTA).ToCharArray(),
        ("" + YEH).ToCharArray()
    };
    /// <summary>
    /// Stem an input buffer of Arabic text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Stem(char[] s, int len)
    {
        len = StemPrefix(s, len);
        len = StemSuffix(s, len);
        return len;
    }

    /// <summary>
    /// Stem a prefix off an Arabic word.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new length of input buffer after stemming.</returns>
    internal virtual int StemPrefix(char[] s, int len)
    {
        for (int i = 0; i < prefixes.Length; i++)
            if (StartsWithCheckLength(s, len, prefixes[i]))
                return DeleteN(s, 0, len, prefixes[i].Length);
        return len;
    }

    /// <summary>
    /// Stem suffix(es) off an Arabic word.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new length of input buffer after stemming</returns>
    internal virtual int StemSuffix(char[] s, int len)
    {
        for (int i = 0; i < suffixes.Length; i++)
            if (EndsWithCheckLength(s, len, suffixes[i]))
                len = DeleteN(s, len - suffixes[i].Length, len, suffixes[i].Length);
        return len;
    }

    /// <summary>
    /// Returns true if the prefix matches and can be stemmed
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "prefix">prefix to check</param>
    /// <returns>true if the prefix matches and can be stemmed</returns>
    internal virtual bool StartsWithCheckLength(char[] s, int len, char[] prefix)
    {
        if (prefix.Length == 1 && len < 4)
        {
            // wa- prefix requires at least 3 characters
            return false;
        }
        else if (len < prefix.Length + 2)
        {
            // other prefixes require only 2.
            return false;
        }
        else
        {
            for (int i = 0; i < prefix.Length; i++)
            {
                if (s[i] != prefix[i])
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Returns true if the suffix matches and can be stemmed
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <param name = "suffix">suffix to check</param>
    /// <returns>true if the suffix matches and can be stemmed</returns>
    internal virtual bool EndsWithCheckLength(char[] s, int len, char[] suffix)
    {
        if (len < suffix.Length + 2)
        {
            // all suffixes require at least 2 characters after stemming
            return false;
        }
        else
        {
            for (int i = 0; i < suffix.Length; i++)
            {
                if (s[len - suffix.Length + i] != suffix[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}