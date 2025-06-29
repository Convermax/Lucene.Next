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

namespace Lucene.Analysis.Fi;
internal class FinnishLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 4)
            return len;
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'ä':
                case 'å':
                    s[i] = 'a';
                    break;
                case 'ö':
                    s[i] = 'o';
                    break;
            }

        len = Step1(s, len);
        len = Step2(s, len);
        len = Step3(s, len);
        len = Norm1(s, len);
        len = Norm2(s, len);
        return len;
    }

    private int Step1(char[] s, int len)
    {
        if (len > 8)
        {
            if (EndsWith(s, len, "kin"))
                return Step1(s, len - 3);
            if (EndsWith(s, len, "ko"))
                return Step1(s, len - 2);
        }

        if (len > 11)
        {
            if (EndsWith(s, len, "dellinen"))
                return len - 8;
            if (EndsWith(s, len, "dellisuus"))
                return len - 9;
        }

        return len;
    }

    private int Step2(char[] s, int len)
    {
        if (len > 5)
        {
            if (EndsWith(s, len, "lla") || EndsWith(s, len, "tse") || EndsWith(s, len, "sti"))
                return len - 3;
            if (EndsWith(s, len, "ni"))
                return len - 2;
            // aa -> a
            if (EndsWith(s, len, "aa"))
                return len - 1;
        }

        return len;
    }

    private int Step3(char[] s, int len)
    {
        if (len > 8)
        {
            if (EndsWith(s, len, "nnen"))
            {
                s[len - 4] = 's';
                return len - 3;
            }

            if (EndsWith(s, len, "ntena"))
            {
                s[len - 5] = 's';
                return len - 4;
            }

            if (EndsWith(s, len, "tten"))
                return len - 4;
            if (EndsWith(s, len, "eiden"))
                return len - 5;
        }

        if (len > 6)
        {
            if (EndsWith(s, len, "neen") || EndsWith(s, len, "niin") || EndsWith(s, len, "seen") || EndsWith(s, len, "teen") || EndsWith(s, len, "inen"))
                return len - 4;
            if (s[len - 3] == 'h' && IsVowel(s[len - 2]) && s[len - 1] == 'n')
                return len - 3;
            if (EndsWith(s, len, "den"))
            {
                s[len - 3] = 's';
                return len - 2;
            }

            if (EndsWith(s, len, "ksen"))
            {
                s[len - 4] = 's';
                return len - 3;
            }

            if (EndsWith(s, len, "ssa") || EndsWith(s, len, "sta") || EndsWith(s, len, "lla") || EndsWith(s, len, "lta") || EndsWith(s, len, "tta") || EndsWith(s, len, "ksi") || EndsWith(s, len, "lle"))
                return len - 3;
        }

        if (len > 5)
        {
            if (EndsWith(s, len, "na") || EndsWith(s, len, "ne"))
                return len - 2;
            if (EndsWith(s, len, "nei"))
                return len - 3;
        }

        if (len > 4)
        {
            if (EndsWith(s, len, "ja") || EndsWith(s, len, "ta"))
                return len - 2;
            if (s[len - 1] == 'a')
                return len - 1;
            if (s[len - 1] == 'n' && IsVowel(s[len - 2]))
                return len - 2;
            if (s[len - 1] == 'n')
                return len - 1;
        }

        return len;
    }

    private int Norm1(char[] s, int len)
    {
        if (len > 5 && EndsWith(s, len, "hde"))
        {
            s[len - 3] = 'k';
            s[len - 2] = 's';
            s[len - 1] = 'i';
        }

        if (len > 4)
        {
            if (EndsWith(s, len, "ei") || EndsWith(s, len, "at"))
                return len - 2;
        }

        if (len > 3)
            switch (s[len - 1])
            {
                case 't':
                case 's':
                case 'j':
                case 'e':
                case 'a':
                case 'i':
                    return len - 1;
            }

        return len;
    }

    private int Norm2(char[] s, int len)
    {
        if (len > 8)
        {
            if (s[len - 1] == 'e' || s[len - 1] == 'o' || s[len - 1] == 'u')
                len--;
        }

        if (len > 4)
        {
            if (s[len - 1] == 'i')
                len--;
            if (len > 4)
            {
                char ch = s[0];
                for (int i = 1; i < len; i++)
                {
                    if (s[i] == ch && (ch == 'k' || ch == 'p' || ch == 't'))
                        len = Delete(s, i--, len);
                    else
                        ch = s[i];
                }
            }
        }

        return len;
    }

    private bool IsVowel(char ch)
    {
        switch (ch)
        {
            case 'a':
            case 'e':
            case 'i':
            case 'o':
            case 'u':
            case 'y':
                return true;
            default:
                return false;
                break;
        }
    }
}