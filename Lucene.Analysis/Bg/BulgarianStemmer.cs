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

namespace Lucene.Analysis.Bg;
internal class BulgarianStemmer
{
    /// <summary>
    /// Stem an input buffer of Bulgarian text.
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Stem(char[] s, int len)
    {
        if (len < 4)
            return len;
        if (len > 5 && EndsWith(s, len, "ища"))
        {
            return len - 3;
        }

        len = RemoveArticle(s, len);
        len = RemovePlural(s, len);
        if (len > 3)
        {
            if (EndsWith(s, len, "я"))
            {
                len--;
            }

            if (EndsWith(s, len, "а") || EndsWith(s, len, "о") || EndsWith(s, len, "е"))
            {
                len--;
            }
        }

        // the rule to rewrite ен -> н is duplicated in the paper.
        // in the perl implementation referenced by the paper, this is fixed.
        // (it is fixed here as well)
        if (len > 4 && EndsWith(s, len, "ен"))
        {
            // replace with н
            s[len - 2] = 'н';
            len--;
        }

        if (len > 5 && s[len - 2] == 'ъ')
        {
            // replace ъN with N
            s[len - 2] = s[len - 1];
            len--;
        }

        return len;
    }

    /// <summary>
    /// Mainly remove the definite article
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>new stemmed length</returns>
    private int RemoveArticle(char[] s, int len)
    {
        if (len > 6 && EndsWith(s, len, "ият"))
            return len - 3;
        if (len > 5)
        {
            if (EndsWith(s, len, "ът") || EndsWith(s, len, "то") || EndsWith(s, len, "те") || EndsWith(s, len, "та") || EndsWith(s, len, "ия"))
            {
                return len - 2;
            }
        }

        if (len > 4 && EndsWith(s, len, "ят"))
        {
            return len - 2;
        }

        return len;
    }

    private int RemovePlural(char[] s, int len)
    {
        if (len > 6)
        {
            // replace with о
            if (EndsWith(s, len, "овци"))
                return len - 3;
            if (EndsWith(s, len, "ове"))
                return len - 3;
            if (EndsWith(s, len, "еве"))
            {
                // replace with й
                s[len - 3] = 'й';
                return len - 2;
            }
        }

        if (len > 5)
        {
            if (EndsWith(s, len, "ища"))
                return len - 3;
            if (EndsWith(s, len, "та"))
                return len - 2;
            if (EndsWith(s, len, "ци"))
            {
                // replace with к
                s[len - 2] = 'к';
                return len - 1;
            }

            if (EndsWith(s, len, "зи"))
            {
                // replace with г
                s[len - 2] = 'г';
                return len - 1;
            }

            if (s[len - 3] == 'е' && s[len - 1] == 'и')
            {
                // replace е with я, remove и
                s[len - 3] = 'я';
                return len - 1;
            }
        }

        if (len > 4)
        {
            if (EndsWith(s, len, "си"))
            {
                // replace with х
                s[len - 2] = 'х';
                return len - 1;
            }

            if (EndsWith(s, len, "и"))
                return len - 1;
        }

        return len;
    }
}