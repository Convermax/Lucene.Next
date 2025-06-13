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

namespace Lucene.Analysis.Ckb;
internal class SoraniNormalizer
{
    internal static readonly char YEH = 'ي';
    internal static readonly char DOTLESS_YEH = 'ى';
    internal static readonly char FARSI_YEH = 'ی';
    internal static readonly char KAF = 'ك';
    internal static readonly char KEHEH = 'ک';
    internal static readonly char HEH = 'ه';
    internal static readonly char AE = 'ە';
    internal static readonly char ZWNJ = '‌';
    internal static readonly char HEH_DOACHASHMEE = 'ھ';
    internal static readonly char TEH_MARBUTA = 'ة';
    internal static readonly char REH = 'ر';
    internal static readonly char RREH = 'ڕ';
    internal static readonly char RREH_ABOVE = 'ڒ';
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
    /// Normalize an input buffer of Sorani text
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
                case YEH:
                case DOTLESS_YEH:
                    s[i] = FARSI_YEH;
                    break;
                case KAF:
                    s[i] = KEHEH;
                    break;
                case ZWNJ:
                    if (i > 0 && s[i - 1] == HEH)
                    {
                        s[i - 1] = AE;
                    }

                    len = Delete(s, i, len);
                    i--;
                    break;
                case HEH:
                    if (i == len - 1)
                    {
                        s[i] = AE;
                    }

                    break;
                case TEH_MARBUTA:
                    s[i] = AE;
                    break;
                case HEH_DOACHASHMEE:
                    s[i] = HEH;
                    break;
                case REH:
                    if (i == 0)
                    {
                        s[i] = RREH;
                    }

                    break;
                case RREH_ABOVE:
                    s[i] = RREH;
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
                    if (Character.GetType(s[i]) == Character.FORMAT)
                    {
                        len = Delete(s, i, len);
                        i--;
                    }

                    break;
            }
        }

        return len;
    }
}