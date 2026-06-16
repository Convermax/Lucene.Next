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

namespace Lucene.Analysis.Fa;
internal class PersianNormalizer
{
    internal static readonly char YEH = 'ي';
    internal static readonly char FARSI_YEH = 'ی';
    internal static readonly char YEH_BARREE = 'ے';
    internal static readonly char KEHEH = 'ک';
    internal static readonly char KAF = 'ك';
    internal static readonly char HAMZA_ABOVE = 'ٔ';
    internal static readonly char HEH_YEH = 'ۀ';
    internal static readonly char HEH_GOAL = 'ہ';
    internal static readonly char HEH = 'ه';
    /// <summary>
    /// Normalize an input buffer of Persian text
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
                case FARSI_YEH:
                case YEH_BARREE:
                    s[i] = YEH;
                    break;
                case KEHEH:
                    s[i] = KAF;
                    break;
                case HEH_YEH:
                case HEH_GOAL:
                    s[i] = HEH;
                    break;
                case HAMZA_ABOVE:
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