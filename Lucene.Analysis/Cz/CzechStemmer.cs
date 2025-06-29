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

namespace Lucene.Analysis.Cz;
internal class CzechStemmer
{
    /// <summary>
    /// Stem an input buffer of Czech text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization
    ///     <p><b>NOTE</b>: Input is expected to be in lowercase, but with diacritical marks</returns>
    internal virtual int Stem(char[] s, int len)
    {
        len = RemoveCase(s, len);
        len = RemovePossessives(s, len);
        if (len > 0)
        {
            len = Normalize(s, len);
        }

        return len;
    }

    private int RemoveCase(char[] s, int len)
    {
        if (len > 7 && EndsWith(s, len, "atech"))
            return len - 5;
        if (len > 6 && (EndsWith(s, len, "ětem") || EndsWith(s, len, "etem") || EndsWith(s, len, "atům")))
            return len - 4;
        if (len > 5 && (EndsWith(s, len, "ech") || EndsWith(s, len, "ich") || EndsWith(s, len, "ích") || EndsWith(s, len, "ého") || EndsWith(s, len, "ěmi") || EndsWith(s, len, "emi") || EndsWith(s, len, "ému") || EndsWith(s, len, "ěte") || EndsWith(s, len, "ete") || EndsWith(s, len, "ěti") || EndsWith(s, len, "eti") || EndsWith(s, len, "ího") || EndsWith(s, len, "iho") || EndsWith(s, len, "ími") || EndsWith(s, len, "ímu") || EndsWith(s, len, "imu") || EndsWith(s, len, "ách") || EndsWith(s, len, "ata") || EndsWith(s, len, "aty") || EndsWith(s, len, "ých") || EndsWith(s, len, "ama") || EndsWith(s, len, "ami") || EndsWith(s, len, "ové") || EndsWith(s, len, "ovi") || EndsWith(s, len, "ými")))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "em") || EndsWith(s, len, "es") || EndsWith(s, len, "ém") || EndsWith(s, len, "ím") || EndsWith(s, len, "ům") || EndsWith(s, len, "at") || EndsWith(s, len, "ám") || EndsWith(s, len, "os") || EndsWith(s, len, "us") || EndsWith(s, len, "ým") || EndsWith(s, len, "mi") || EndsWith(s, len, "ou")))
            return len - 2;
        if (len > 3)
        {
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                case 'i':
                case 'o':
                case 'u':
                case 'ů':
                case 'y':
                case 'á':
                case 'é':
                case 'í':
                case 'ý':
                case 'ě':
                    return len - 1;
            }
        }

        return len;
    }

    private int RemovePossessives(char[] s, int len)
    {
        if (len > 5 && (EndsWith(s, len, "ov") || EndsWith(s, len, "in") || EndsWith(s, len, "ův")))
            return len - 2;
        return len;
    }

    private int Normalize(char[] s, int len)
    {
        if (EndsWith(s, len, "čt"))
        {
            // čt -> ck
            s[len - 2] = 'c';
            s[len - 1] = 'k';
            return len;
        }

        if (EndsWith(s, len, "št"))
        {
            // št -> sk
            s[len - 2] = 's';
            s[len - 1] = 'k';
            return len;
        }

        switch (s[len - 1])
        {
            case 'c':
            case 'č':
                s[len - 1] = 'k';
                return len;
            case 'z':
            case 'ž':
                s[len - 1] = 'h';
                return len;
        }

        if (len > 1 && s[len - 2] == 'e')
        {
            // e* > *
            s[len - 2] = s[len - 1];
            return len - 1;
        }

        if (len > 2 && s[len - 2] == 'ů')
        {
            // *ů* -> *o*
            s[len - 2] = 'o';
            return len;
        }

        return len;
    }
}