using Lucene.Analysis.Pt;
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

namespace Lucene.Analysis.Gl;
internal class GalicianStemmer : RSLPStemmerBase
{
    private static readonly Step plural, unification, adverb, augmentative, noun, verb, vowel;
    static GalicianStemmer()
    {
        Dictionary<string, Step> steps = Parse(typeof(GalicianStemmer), "galician.rslp");
        plural = steps["Plural"];
        unification = steps["Unification"];
        adverb = steps["Adverb"];
        augmentative = steps["Augmentative"];
        noun = steps["Noun"];
        verb = steps["Verb"];
        vowel = steps["Vowel"];
    }

    /// <summary>
    /// </summary>
    /// <param name = "s">buffer, oversized to at least <code>len+1</code></param>
    /// <param name = "len">initial valid length of buffer</param>
    /// <returns>new valid length, stemmed</returns>
    internal virtual int Stem(char[] s, int len)
    {
        if (Asserts.Enabled && !(s.Length >= len + 1))
            throw new InvalidOperationException("this stemmer requires an oversized array of at least 1");
        len = plural.Apply(s, len);
        len = unification.Apply(s, len);
        len = adverb.Apply(s, len);
        int oldlen;
        do
        {
            oldlen = len;
            len = augmentative.Apply(s, len);
        }
        while (len != oldlen);
        oldlen = len;
        len = noun.Apply(s, len);
        if (len == oldlen)
        {
            /* suffix not removed */
            len = verb.Apply(s, len);
        }

        len = vowel.Apply(s, len);
        // RSLG accent removal
        for (int i = 0; i < len; i++)
            switch (s[i])
            {
                case 'á':
                    s[i] = 'a';
                    break;
                case 'é':
                case 'ê':
                    s[i] = 'e';
                    break;
                case 'í':
                    s[i] = 'i';
                    break;
                case 'ó':
                    s[i] = 'o';
                    break;
                case 'ú':
                    s[i] = 'u';
                    break;
            }

        return len;
    }
}