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
public class ProtectedTermFilter : ConditionalTokenFilter
{
    private readonly CharArraySet protectedTerms;
    private readonly CharTermAttribute termAtt;
    /// <summary>
    /// Creates a new ProtectedTermFilter
    /// </summary>
    /// <param name = "protectedTerms">the set of terms to skip the wrapped filters for</param>
    /// <param name = "input">the input TokenStream</param>
    /// <param name = "inputFactory">a factory function to create the wrapped filter(s)</param>
    public ProtectedTermFilter(CharArraySet protectedTerms, TokenStream input, Func<TokenStream, TokenStream> inputFactory) : base(input, inputFactory)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.protectedTerms = protectedTerms;
    }

    protected override bool ShouldFilter()
    {
        bool b = protectedTerms.Contains(termAtt.Buffer(), 0, termAtt.Length);
        return b == false;
    }
}