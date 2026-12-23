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
internal class RepEntry
{
    private readonly string pattern;
    private readonly string replacement;
    private readonly bool mustStart;
    private readonly bool mustEnd;
    private readonly int patternLen;
    internal RepEntry(string rawPattern, string rawReplacement)
    {
        mustStart = rawPattern.StartsWith("^", StringComparison.Ordinal);
        mustEnd = rawPattern.EndsWith("$", StringComparison.Ordinal);
        pattern = rawPattern.Substring(mustStart ? 1 : 0, (rawPattern.Length - (mustEnd ? 1 : 0)) - (mustStart ? 1 : 0));
        replacement = rawReplacement.Replace('_', ' ');
        patternLen = pattern.Length;
    }

    internal virtual bool IsMiddle()
    {
        return !mustStart && !mustEnd;
    }

    internal virtual IList<string> Substitute(string word)
    {
        if (mustStart)
        {
            bool matches = mustEnd ? word.Equals(pattern) : word.StartsWith(pattern, StringComparison.Ordinal);
            return matches ? Collections.SingletonList(replacement + word.Substring(patternLen)) : Collections.EmptyList<string>();
        }

        if (mustEnd)
        {
            return word.EndsWith(pattern, StringComparison.Ordinal) ? Collections.SingletonList(word.Substring(0, word.Length - patternLen) + replacement) : Collections.EmptyList<string>();
        }

        int pos = word.IndexOf(pattern, StringComparison.Ordinal);
        if (pos < 0)
            return Collections.EmptyList<string>();
        IList<string> result = new List<string>();
        while (pos >= 0)
        {
            result.Add(word.Substring(0, pos) + replacement + word.Substring(pos + patternLen));
            pos = word.IndexOf(pattern, pos + 1, StringComparison.Ordinal);
        }

        return result;
    }

    public override string ToString()
    {
        return (mustStart ? "^" : "") + pattern + (mustEnd ? "$" : "") + "->" + replacement;
    }
}