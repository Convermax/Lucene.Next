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

namespace Lucene.Analysis.De;
internal class GermanLightStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'ä':
                case 'à':
                case 'á':
                case 'â':
                    s[i] = 'a';
                    break;
                case 'ö':
                case 'ò':
                case 'ó':
                case 'ô':
                    s[i] = 'o';
                    break;
                case 'ï':
                case 'ì':
                case 'í':
                case 'î':
                    s[i] = 'i';
                    break;
                case 'ü':
                case 'ù':
                case 'ú':
                case 'û':
                    s[i] = 'u';
                    break;
            }

        len = Step1(s, len);
        return Step2(s, len);
    }

    private bool StEnding(char ch)
    {
        switch (ch)
        {
            case 'b':
            case 'd':
            case 'f':
            case 'g':
            case 'h':
            case 'k':
            case 'l':
            case 'm':
            case 'n':
            case 't':
                return true;
            default:
                return false;
                break;
        }
    }

    private int Step1(char[] s, int len)
    {
        if (len > 5 && s[len - 3] == 'e' && s[len - 2] == 'r' && s[len - 1] == 'n')
            return len - 3;
        if (len > 4 && s[len - 2] == 'e')
            switch (s[len - 1])
            {
                case 'm':
                case 'n':
                case 'r':
                case 's':
                    return len - 2;
            }

        if (len > 3 && s[len - 1] == 'e')
            return len - 1;
        if (len > 3 && s[len - 1] == 's' && StEnding(s[len - 2]))
            return len - 1;
        return len;
    }

    private int Step2(char[] s, int len)
    {
        if (len > 5 && s[len - 3] == 'e' && s[len - 2] == 's' && s[len - 1] == 't')
            return len - 3;
        if (len > 4 && s[len - 2] == 'e' && (s[len - 1] == 'r' || s[len - 1] == 'n'))
            return len - 2;
        if (len > 4 && s[len - 2] == 's' && s[len - 1] == 't' && StEnding(s[len - 3]))
            return len - 2;
        return len;
    }
}