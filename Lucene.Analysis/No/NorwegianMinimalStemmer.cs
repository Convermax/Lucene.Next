using static Lucene.Analysis.No.NorwegianLightStemmer;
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

namespace Lucene.Analysis.No;
internal class NorwegianMinimalStemmer
{
    internal readonly bool useBokmaal;
    internal readonly bool useNynorsk;
    /// <summary>
    /// Creates a new NorwegianMinimalStemmer
    /// </summary>
    /// <param name = "flags">set to {@link NorwegianLightStemmer#BOKMAAL}, {@link
    ///     NorwegianLightStemmer#NYNORSK}, or both.</param>
    internal NorwegianMinimalStemmer(int flags)
    {
        if (flags <= 0 || flags > BOKMAAL + NYNORSK)
        {
            throw new ArgumentException("invalid flags");
        }

        useBokmaal = (flags & BOKMAAL) != 0;
        useNynorsk = (flags & NYNORSK) != 0;
    }

    internal virtual int Stem(char[] s, int len)
    {
        // Remove genitiv s
        if (len > 4 && s[len - 1] == 's')
            len--;
        if (len > 5 && (EndsWith(s, len, "ene") || (EndsWith(s, len, "ane") && useNynorsk)))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "er") || EndsWith(s, len, "en") || EndsWith(s, len, "et") || (EndsWith(s, len, "ar") && useNynorsk)))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                    return len - 1;
            }

        return len;
    }
}