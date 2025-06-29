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

namespace Lucene.Analysis.Fr;
internal class FrenchLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len > 5 && s[len - 1] == 'x')
        {
            if (s[len - 3] == 'a' && s[len - 2] == 'u' && s[len - 4] != 'e')
                s[len - 2] = 'l';
            len--;
        }

        if (len > 3 && s[len - 1] == 'x')
            len--;
        if (len > 3 && s[len - 1] == 's')
            len--;
        if (len > 9 && EndsWith(s, len, "issement"))
        {
            len -= 6;
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 8 && EndsWith(s, len, "issant"))
        {
            len -= 4;
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 6 && EndsWith(s, len, "ement"))
        {
            len -= 4;
            if (len > 3 && EndsWith(s, len, "ive"))
            {
                len--;
                s[len - 1] = 'f';
            }

            return Norm(s, len);
        }

        if (len > 11 && EndsWith(s, len, "ficatrice"))
        {
            len -= 5;
            s[len - 2] = 'e';
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 10 && EndsWith(s, len, "ficateur"))
        {
            len -= 4;
            s[len - 2] = 'e';
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 9 && EndsWith(s, len, "catrice"))
        {
            len -= 3;
            s[len - 4] = 'q';
            s[len - 3] = 'u';
            s[len - 2] = 'e';
            // s[len-1] = 'r' <-- unnecessary, already 'r'.
            return Norm(s, len);
        }

        if (len > 8 && EndsWith(s, len, "cateur"))
        {
            len -= 2;
            s[len - 4] = 'q';
            s[len - 3] = 'u';
            s[len - 2] = 'e';
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 8 && EndsWith(s, len, "atrice"))
        {
            len -= 4;
            s[len - 2] = 'e';
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 7 && EndsWith(s, len, "ateur"))
        {
            len -= 3;
            s[len - 2] = 'e';
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 6 && EndsWith(s, len, "trice"))
        {
            len--;
            s[len - 3] = 'e';
            s[len - 2] = 'u';
            s[len - 1] = 'r';
        }

        if (len > 5 && EndsWith(s, len, "ième"))
            return Norm(s, len - 4);
        if (len > 7 && EndsWith(s, len, "teuse"))
        {
            len -= 2;
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 6 && EndsWith(s, len, "teur"))
        {
            len--;
            s[len - 1] = 'r';
            return Norm(s, len);
        }

        if (len > 5 && EndsWith(s, len, "euse"))
            return Norm(s, len - 2);
        if (len > 8 && EndsWith(s, len, "ère"))
        {
            len--;
            s[len - 2] = 'e';
            return Norm(s, len);
        }

        if (len > 7 && EndsWith(s, len, "ive"))
        {
            len--;
            s[len - 1] = 'f';
            return Norm(s, len);
        }

        if (len > 4 && (EndsWith(s, len, "folle") || EndsWith(s, len, "molle")))
        {
            len -= 2;
            s[len - 1] = 'u';
            return Norm(s, len);
        }

        if (len > 9 && EndsWith(s, len, "nnelle"))
            return Norm(s, len - 5);
        if (len > 9 && EndsWith(s, len, "nnel"))
            return Norm(s, len - 3);
        if (len > 4 && EndsWith(s, len, "ète"))
        {
            len--;
            s[len - 2] = 'e';
        }

        if (len > 8 && EndsWith(s, len, "ique"))
            len -= 4;
        if (len > 8 && EndsWith(s, len, "esse"))
            return Norm(s, len - 3);
        if (len > 7 && EndsWith(s, len, "inage"))
            return Norm(s, len - 3);
        if (len > 9 && EndsWith(s, len, "isation"))
        {
            len -= 7;
            if (len > 5 && EndsWith(s, len, "ual"))
                s[len - 2] = 'e';
            return Norm(s, len);
        }

        if (len > 9 && EndsWith(s, len, "isateur"))
            return Norm(s, len - 7);
        if (len > 8 && EndsWith(s, len, "ation"))
            return Norm(s, len - 5);
        if (len > 8 && EndsWith(s, len, "ition"))
            return Norm(s, len - 5);
        return Norm(s, len);
    }

    private int Norm(char[] s, int len)
    {
        if (len > 4)
        {
            for (int i = 0; i < len; i++)
                switch (s[i])
                {
                    case 'à':
                    case 'á':
                    case 'â':
                        s[i] = 'a';
                        break;
                    case 'ô':
                        s[i] = 'o';
                        break;
                    case 'è':
                    case 'é':
                    case 'ê':
                        s[i] = 'e';
                        break;
                    case 'ù':
                    case 'û':
                        s[i] = 'u';
                        break;
                    case 'î':
                        s[i] = 'i';
                        break;
                    case 'ç':
                        s[i] = 'c';
                        break;
                }

            char ch = s[0];
            for (int i = 1; i < len; i++)
            {
                if (s[i] == ch && Character.IsLetter(ch))
                    len = Delete(s, i--, len);
                else
                    ch = s[i];
            }
        }

        if (len > 4 && EndsWith(s, len, "ie"))
            len -= 2;
        if (len > 4)
        {
            if (s[len - 1] == 'r')
                len--;
            if (s[len - 1] == 'e')
                len--;
            if (s[len - 1] == 'e')
                len--;
            if (s[len - 1] == s[len - 2] && Character.IsLetter(s[len - 1]))
                len--;
        }

        return len;
    }
}