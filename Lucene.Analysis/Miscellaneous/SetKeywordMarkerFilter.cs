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
public sealed class SetKeywordMarkerFilter : KeywordMarkerFilter
{
    private readonly CharTermAttribute termAtt;
    private readonly CharArraySet keywordSet;
    /// <summary>
    /// Create a new {@link SetKeywordMarkerFilter}, that marks the current token as a keyword if the
    /// tokens term buffer is contained in the given set via the {@link KeywordAttribute}.
    /// </summary>
    /// <param name = "in">TokenStream to filter</param>
    /// <param name = "keywordSet">the keywords set to lookup the current termbuffer</param>
    public SetKeywordMarkerFilter(TokenStream @in, CharArraySet keywordSet) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.keywordSet = Objects.RequireNonNull(keywordSet, "keywordSet");
    }

    protected override bool IsKeyword()
    {
        return keywordSet.Contains(termAtt.Buffer, 0, termAtt.Length);
    }
}