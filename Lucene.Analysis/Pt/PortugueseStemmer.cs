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

namespace Lucene.Analysis.Pt;
internal class PortugueseStemmer : RSLPStemmerBase
{
    private static readonly Step plural, feminine, adverb, augmentative, noun, verb, vowel;
    static PortugueseStemmer()
    {
        Dictionary<string, Step> steps = Parse(typeof(PortugueseStemmer), "portuguese.rslp");
        plural = steps["Plural"];
        feminine = steps["Feminine"];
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
        len = adverb.Apply(s, len);
        len = feminine.Apply(s, len);
        len = augmentative.Apply(s, len);
        int oldlen = len;
        len = noun.Apply(s, len);
        if (len == oldlen)
        {
            /* suffix not removed */
            oldlen = len;
            len = verb.Apply(s, len);
            if (len == oldlen)
            {
                /* suffix not removed */
                len = vowel.Apply(s, len);
            }
        }

        // rslp accent removal
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case 'à':
                case 'á':
                case 'â':
                case 'ã':
                case 'ä':
                case 'å':
                    s[i] = 'a';
                    break;
                case 'ç':
                    s[i] = 'c';
                    break;
                case 'è':
                case 'é':
                case 'ê':
                case 'ë':
                    s[i] = 'e';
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
                case 'ò':
                case 'ó':
                case 'ô':
                case 'õ':
                case 'ö':
                    s[i] = 'o';
                    break;
                case 'ù':
                case 'ú':
                case 'û':
                case 'ü':
                    s[i] = 'u';
                    break;
                case 'ý':
                case 'ÿ':
                    s[i] = 'y';
                    break;
            }
        }

        return len;
    }
}