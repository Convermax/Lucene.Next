using Lucene.Util;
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

namespace Lucene.Analysis.Hunspell;
internal class CompoundRule
{
    private readonly char[] data;
    private readonly Dictionary dictionary;
    internal CompoundRule(string rule, Dictionary dictionary)
    {
        this.dictionary = dictionary;
        StringBuilder parsedFlags = new StringBuilder();
        int pos = 0;
        while (pos < rule.Length)
        {
            int lParen = rule.IndexOf('(', pos);
            if (lParen < 0)
            {
                parsedFlags.Append(dictionary.flagParsingStrategy.ParseFlags(rule.Substring(pos)));
                break;
            }

            parsedFlags.Append(dictionary.flagParsingStrategy.ParseFlags(rule.Substring(pos, lParen - pos)));
            int rParen = rule.IndexOf(')', lParen + 1);
            if (rParen < 0)
            {
                throw new ArgumentException("Unmatched parentheses: " + rule);
            }

            parsedFlags.Append(dictionary.flagParsingStrategy.ParseFlags(rule.Substring(lParen + 1, rParen - (lParen + 1))));
            pos = rParen + 1;
            if (pos < rule.Length && (rule.CharAt(pos) == '?' || rule.CharAt(pos) == '*'))
            {
                parsedFlags.Append(rule.CharAt(pos++));
            }
        }

        data = parsedFlags.ToString().ToCharArray();
    }

    internal virtual bool MayMatch(IList<IntsRef> words)
    {
        return Match(words, 0, 0, false);
    }

    internal virtual bool FullyMatches(IList<IntsRef> words)
    {
        return Match(words, 0, 0, true);
    }

    private bool Match(IList<IntsRef> words, int patternIndex, int wordIndex, bool fully)
    {
        if (patternIndex >= data.Length)
        {
            return wordIndex >= words.Count;
        }

        if (wordIndex >= words.Count && !fully)
        {
            return true;
        }

        char flag = data[patternIndex];
        if (patternIndex < data.Length - 1 && data[patternIndex + 1] == '*')
        {
            int startWI = wordIndex;
            while (wordIndex < words.Count && dictionary.HasFlag(words[wordIndex], flag))
            {
                wordIndex++;
            }

            while (wordIndex >= startWI)
            {
                if (Match(words, patternIndex + 2, wordIndex, fully))
                {
                    return true;
                }

                wordIndex--;
            }

            return false;
        }

        bool currentWordMatches = wordIndex < words.Count && dictionary.HasFlag(words[wordIndex], flag);
        if (patternIndex < data.Length - 1 && data[patternIndex + 1] == '?')
        {
            if (currentWordMatches && Match(words, patternIndex + 2, wordIndex + 1, fully))
            {
                return true;
            }

            return Match(words, patternIndex + 2, wordIndex, fully);
        }

        return currentWordMatches && Match(words, patternIndex + 1, wordIndex + 1, fully);
    }

    public override string ToString()
    {
        return new string (data);
    }
}