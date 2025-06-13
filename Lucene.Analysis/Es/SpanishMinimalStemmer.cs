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

namespace Lucene.Analysis.Es;
[Obsolete("Obsolete")]
internal class SpanishMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 4 || s[len - 1] != 's')
            return len;
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'à':
                case 'á':
                case 'â':
                case 'ä':
                    s[i] = 'a';
                    break;
                case 'ò':
                case 'ó':
                case 'ô':
                case 'ö':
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
                case 'ñ':
                    s[i] = 'n';
                    break;
            }

        switch (s[len - 1])
        {
            case 's':
                if (s[len - 2] == 'a' || s[len - 2] == 'o')
                {
                    return len - 1;
                }

                if (s[len - 2] == 'e')
                {
                    if (s[len - 3] == 's' && s[len - 4] == 'e')
                    {
                        return len - 2;
                    }

                    if (s[len - 3] == 'c')
                    {
                        s[len - 3] = 'z';
                        return len - 2;
                    }
                    else
                    {
                        return len - 2;
                    }
                }
                else
                {
                    return len - 1;
                }
        }

        return len;
    }
}