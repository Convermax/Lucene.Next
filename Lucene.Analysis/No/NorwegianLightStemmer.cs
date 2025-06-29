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
internal class NorwegianLightStemmer
{
    /// <summary>
    /// Constant to remove Bokmål-specific endings
    /// </summary>
    internal static readonly int BOKMAAL = 1;
    /// <summary>
    /// Constant to remove Nynorsk-specific endings
    /// </summary>
    internal static readonly int NYNORSK = 2;
    internal readonly bool useBokmaal;
    internal readonly bool useNynorsk;
    /// <summary>
    /// Creates a new NorwegianLightStemmer
    /// </summary>
    /// <param name = "flags">set to {@link #BOKMAAL}, {@link #NYNORSK}, or both.</param>
    internal NorwegianLightStemmer(int flags)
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
        // Remove posessive -s (bilens -> bilen) and continue checking
        if (len > 4 && s[len - 1] == 's')
            len--;
        // Remove common endings, single-pass
        if (len > 7 && ((EndsWith(s, len, "heter") && useBokmaal) || (EndsWith(s, len, "heten") && useBokmaal) || (EndsWith(s, len, "heita") && useNynorsk)))
            return len - 5;
        // Remove Nynorsk common endings, single-pass
        if (len > 8 && useNynorsk && (EndsWith(s, len, "heiter") || EndsWith(s, len, "leiken") || EndsWith(s, len, "leikar")))
            return len - 6;
        if (len > 5 && (EndsWith(s, len, "dom") || (EndsWith(s, len, "het") && useBokmaal)))
            return len - 3;
        if (len > 6 && useNynorsk && (EndsWith(s, len, "heit") || EndsWith(s, len, "semd") || EndsWith(s, len, "leik")))
            return len - 4;
        if (len > 7 && (EndsWith(s, len, "elser") || EndsWith(s, len, "elsen")))
            return len - 5;
        if (len > 6 && ((EndsWith(s, len, "ende") && useBokmaal) || (EndsWith(s, len, "ande") && useNynorsk) || EndsWith(s, len, "else") || (EndsWith(s, len, "este") && useBokmaal) || (EndsWith(s, len, "aste") && useNynorsk) || (EndsWith(s, len, "eren") && useBokmaal) || (EndsWith(s, len, "aren") && useNynorsk)))
            return len - 4;
        if (len > 5 && ((EndsWith(s, len, "ere") && useBokmaal) || (EndsWith(s, len, "are") && useNynorsk) || (EndsWith(s, len, "est") && useBokmaal) || (EndsWith(s, len, "ast") && useNynorsk) || EndsWith(s, len, "ene") || (EndsWith(s, len, "ane") && useNynorsk)))
            return len - 3;
        if (len > 4 && (EndsWith(s, len, "er") || EndsWith(s, len, "en") || EndsWith(s, len, "et") || (EndsWith(s, len, "ar") && useNynorsk) || (EndsWith(s, len, "st") && useBokmaal) || EndsWith(s, len, "te")))
            return len - 2;
        if (len > 3)
            switch (s[len - 1])
            {
                case 'a':
                case 'e':
                case 'n':
                    return len - 1;
            }

        return len;
    }
}