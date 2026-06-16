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

namespace Lucene.Analysis.Ar;
internal class ArabicNormalizer
{
    internal static readonly char ALEF = 'ا';
    internal static readonly char ALEF_MADDA = 'آ';
    internal static readonly char ALEF_HAMZA_ABOVE = 'أ';
    internal static readonly char ALEF_HAMZA_BELOW = 'إ';
    internal static readonly char YEH = 'ي';
    internal static readonly char DOTLESS_YEH = 'ى';
    internal static readonly char TEH_MARBUTA = 'ة';
    internal static readonly char HEH = 'ه';
    internal static readonly char TATWEEL = 'ـ';
    internal static readonly char FATHATAN = 'ً';
    internal static readonly char DAMMATAN = 'ٌ';
    internal static readonly char KASRATAN = 'ٍ';
    internal static readonly char FATHA = 'َ';
    internal static readonly char DAMMA = 'ُ';
    internal static readonly char KASRA = 'ِ';
    internal static readonly char SHADDA = 'ّ';
    internal static readonly char SUKUN = 'ْ';
    /// <summary>
    /// Normalize an input buffer of Arabic text
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Normalize(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case ALEF_MADDA:
                case ALEF_HAMZA_ABOVE:
                case ALEF_HAMZA_BELOW:
                    s[i] = ALEF;
                    break;
                case DOTLESS_YEH:
                    s[i] = YEH;
                    break;
                case TEH_MARBUTA:
                    s[i] = HEH;
                    break;
                case TATWEEL:
                case KASRATAN:
                case DAMMATAN:
                case FATHATAN:
                case FATHA:
                case DAMMA:
                case KASRA:
                case SHADDA:
                case SUKUN:
                    len = Delete(s, i, len);
                    i--;
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}