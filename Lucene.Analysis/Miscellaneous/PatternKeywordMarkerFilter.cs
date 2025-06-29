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

namespace Lucene.Analysis.Miscellaneous;
public sealed class PatternKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly Matcher matcher;
    /// <summary>
    /// Create a new {@link PatternKeywordMarkerFilter}, that marks the current token as a keyword if
    /// the tokens term buffer matches the provided {@link Pattern} via the {@link KeywordAttribute}.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    /// <param name = "pattern">the pattern to apply to the incoming term buffer</param>
    public PatternKeywordMarkerFilter(TokenStream @in, Regex pattern) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.matcher = pattern.Matcher("");
    }

    protected override bool IsKeyword()
    {
        matcher.Reset(termAtt);
        return matcher.Matches();
    }
}