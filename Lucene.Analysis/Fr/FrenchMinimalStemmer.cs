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

namespace Lucene.Analysis.Fr;
internal class FrenchMinimalStemmer
{
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 6)
            return len;
        if (s[len - 1] == 'x')
        {
            if (s[len - 3] == 'a' && s[len - 2] == 'u')
                s[len - 2] = 'l';
            return len - 1;
        }

        if (s[len - 1] == 's')
            len--;
        if (s[len - 1] == 'r')
            len--;
        if (s[len - 1] == 'e')
            len--;
        if (s[len - 1] == 'é')
            len--;
        if (s[len - 1] == s[len - 2] && Character.IsLetter(s[len - 1]))
            len--;
        return len;
    }
}