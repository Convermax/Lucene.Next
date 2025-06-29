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

namespace Lucene.Analysis.Ru;
internal class RussianLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        len = RemoveCase(s, len);
        return Normalize(s, len);
    }

    private int Normalize(char[] s, int len)
    {
        if (len > 3)
            switch (s[len - 1])
            {
                case 'ь':
                case 'и':
                    return len - 1;
                case 'н':
                    if (s[len - 2] == 'н')
                        return len - 1;
                    break;
            }

        return len;
    }

    private int RemoveCase(char[] s, int len)
    {
        if (len > 6 && (EndsWith(s, len, "иями") || EndsWith(s, len, "оями")))
            return len - 4;
        if (len > 5 && (EndsWith(s, len, "иям") || EndsWith(s, len, "иях") || EndsWith(s, len, "оях") || EndsWith(s, len, "ями") || EndsWith(s, len, "оям") || EndsWith(s, len, "оьв") || EndsWith(s, len, "ами") || EndsWith(s, len, "его") || EndsWith(s, len, "ему") || EndsWith(s, len, "ери") || EndsWith(s, len, "ими") || EndsWith(s, len, "ого") || EndsWith(s, len, "ому") || EndsWith(s, len, "ыми") || EndsWith(s, len, "оев")))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "ая") || EndsWith(s, len, "яя") || EndsWith(s, len, "ях") || EndsWith(s, len, "юю") || EndsWith(s, len, "ах") || EndsWith(s, len, "ею") || EndsWith(s, len, "их") || EndsWith(s, len, "ия") || EndsWith(s, len, "ию") || EndsWith(s, len, "ьв") || EndsWith(s, len, "ою") || EndsWith(s, len, "ую") || EndsWith(s, len, "ям") || EndsWith(s, len, "ых") || EndsWith(s, len, "ея") || EndsWith(s, len, "ам") || EndsWith(s, len, "ем") || EndsWith(s, len, "ей") || EndsWith(s, len, "ём") || EndsWith(s, len, "ев") || EndsWith(s, len, "ий") || EndsWith(s, len, "им") || EndsWith(s, len, "ое") || EndsWith(s, len, "ой") || EndsWith(s, len, "ом") || EndsWith(s, len, "ов") || EndsWith(s, len, "ые") || EndsWith(s, len, "ый") || EndsWith(s, len, "ым") || EndsWith(s, len, "ми")))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'а':
                case 'е':
                case 'и':
                case 'о':
                case 'у':
                case 'й':
                case 'ы':
                case 'я':
                case 'ь':
                    return len - 1;
            }

        return len;
    }
}