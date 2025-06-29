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

namespace Lucene.Analysis.Pt;
internal class PortugueseLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 4)
            return len;
        len = RemoveSuffix(s, len);
        if (len > 3 && s[len - 1] == 'a')
            len = NormFeminine(s, len);
        if (len > 4)
            switch (s[len - 1])
            {
                case 'e':
                case 'a':
                case 'o':
                    len--;
                    break;
            }

        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'à':
                case 'á':
                case 'â':
                case 'ä':
                case 'ã':
                    s[i] = 'a';
                    break;
                case 'ò':
                case 'ó':
                case 'ô':
                case 'ö':
                case 'õ':
                    s[i] = 'o';
                    break;
                case 'è':
                case 'é':
                case 'ê':
                case 'ë':
                    s[i] = 'e';
                    break;
                case 'ù':
                case 'ú':
                case 'û':
                case 'ü':
                    s[i] = 'u';
                    break;
                case 'ì':
                case 'í':
                case 'î':
                case 'ï':
                    s[i] = 'i';
                    break;
                case 'ç':
                    s[i] = 'c';
                    break;
            }

        return len;
    }

    private int RemoveSuffix(char[] s, int len)
    {
        if (len > 4 && EndsWith(s, len, "es"))
            switch (s[len - 3])
            {
                case 'r':
                case 's':
                case 'l':
                case 'z':
                    return len - 2;
            }

        if (len > 3 && EndsWith(s, len, "ns"))
        {
            s[len - 2] = 'm';
            return len - 1;
        }

        if (len > 4 && (EndsWith(s, len, "eis") || EndsWith(s, len, "éis")))
        {
            s[len - 3] = 'e';
            s[len - 2] = 'l';
            return len - 1;
        }

        if (len > 4 && EndsWith(s, len, "ais"))
        {
            s[len - 2] = 'l';
            return len - 1;
        }

        if (len > 4 && EndsWith(s, len, "óis"))
        {
            s[len - 3] = 'o';
            s[len - 2] = 'l';
            return len - 1;
        }

        if (len > 4 && EndsWith(s, len, "is"))
        {
            s[len - 1] = 'l';
            return len;
        }

        if (len > 3 && (EndsWith(s, len, "ões") || EndsWith(s, len, "ães")))
        {
            len--;
            s[len - 2] = 'ã';
            s[len - 1] = 'o';
            return len;
        }

        if (len > 6 && EndsWith(s, len, "mente"))
            return len - 5;
        if (len > 3 && s[len - 1] == 's')
            return len - 1;
        return len;
    }

    private int NormFeminine(char[] s, int len)
    {
        if (len > 7 && (EndsWith(s, len, "inha") || EndsWith(s, len, "iaca") || EndsWith(s, len, "eira")))
        {
            s[len - 1] = 'o';
            return len;
        }

        if (len > 6)
        {
            if (EndsWith(s, len, "osa") || EndsWith(s, len, "ica") || EndsWith(s, len, "ida") || EndsWith(s, len, "ada") || EndsWith(s, len, "iva") || EndsWith(s, len, "ama"))
            {
                s[len - 1] = 'o';
                return len;
            }

            if (EndsWith(s, len, "ona"))
            {
                s[len - 3] = 'ã';
                s[len - 2] = 'o';
                return len - 1;
            }

            if (EndsWith(s, len, "ora"))
                return len - 1;
            if (EndsWith(s, len, "esa"))
            {
                s[len - 3] = 'ê';
                return len - 1;
            }

            if (EndsWith(s, len, "na"))
            {
                s[len - 1] = 'o';
                return len;
            }
        }

        return len;
    }
}