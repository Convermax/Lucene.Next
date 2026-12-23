using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Pattern;
public sealed class PatternReplaceFilter : TokenFilter
{
    private readonly string replacement;
    private readonly bool all;
    private readonly bool ignoreKeywords;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAtt;
    private readonly Matcher m;
    /// <summary>
    /// Constructs an instance to replace either the first, or all occurrences
    /// </summary>
    /// <param name = "in">the TokenStream to process</param>
    /// <param name = "p">the patterm to apply to each Token</param>
    /// <param name = "replacement">the "replacement string" to substitute, if null a blank string will be used.
    ///     Note that this is not the literal string that will be used, '$' and '\' have special
    ///     meaning.</param>
    /// <param name = "all">if true, all matches will be replaced otherwise just the first match.</param>
    /// <remarks>@seeMatcher#quoteReplacement</remarks>
    public PatternReplaceFilter(TokenStream @in, Regex p, string replacement, bool all) : this(@in, p, replacement, all, false)
    {
    }

    /// <summary>
    /// Constructs an instance to replace either the first, or all occurrences
    /// </summary>
    /// <param name = "in">the TokenStream to process</param>
    /// <param name = "p">the patterm to apply to each Token</param>
    /// <param name = "replacement">the "replacement string" to substitute, if null a blank string will be used.
    ///     Note that this is not the literal string that will be used, '$' and '\' have special
    ///     meaning.</param>
    /// <param name = "all">if true, all matches will be replaced otherwise just the first match.</param>
    /// <param name = "ignoreKeywords">if true, tokens with KeywordAttribute set to true will not be processed</param>
    /// <remarks>@seeMatcher#quoteReplacement</remarks>
    public PatternReplaceFilter(TokenStream @in, Regex p, string replacement, bool all, bool ignoreKeywords) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAtt = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
        this.replacement = (null == replacement) ? "" : replacement;
        this.all = all;
        this.ignoreKeywords = ignoreKeywords;
        this.m = p.Matcher(termAtt);
    }

    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
            return false;
        if (ignoreKeywords && keywordAtt.IsKeyword())
        {
            return true;
        }

        m.Reset();
        if (m.Find())
        {
            // replaceAll/replaceFirst will reset() this previous find.
            string transformed = all ? m.ReplaceAll(replacement) : m.ReplaceFirst(replacement);
            termAtt.SetEmpty().Append(transformed);
        }

        return true;
    }
}