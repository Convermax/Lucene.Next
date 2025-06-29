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
public sealed class KeepWordFilter : FilteringTokenFilter
{
    private readonly CharArraySet words;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Create a new {@link KeepWordFilter}.
    /// 
    /// <p><b>NOTE</b>: The words set passed to this constructor will be directly used by this filter
    /// and should not be modified.
    /// </summary>
    /// <param name = "in">the {@link TokenStream} to consume</param>
    /// <param name = "words">the words to keep</param>
    public KeepWordFilter(TokenStream @in, CharArraySet words) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.words = Objects.RequireNonNull(words, "words");
    }

    protected override bool Accept()
    {
        return words.Contains(termAtt.Buffer(), 0, termAtt.Length);
    }
}