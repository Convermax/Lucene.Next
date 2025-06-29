using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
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

namespace Lucene.Analysis.No;
public sealed class NorwegianLightStemFilter : TokenFilter
{
    private readonly NorwegianLightStemmer stemmer;
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Calls {@link #NorwegianLightStemFilter(TokenStream, int) NorwegianLightStemFilter(input,
    /// BOKMAAL)}
    /// </summary>
    public NorwegianLightStemFilter(TokenStream input) : this(input, NorwegianLightStemmer.BOKMAAL)
    {
    }

    /// <summary>
    /// Creates a new NorwegianLightStemFilter
    /// </summary>
    /// <param name = "flags">set to {@link NorwegianLightStemmer#BOKMAAL}, {@link
    ///     NorwegianLightStemmer#NYNORSK}, or both.</param>
    public NorwegianLightStemFilter(TokenStream input, int flags) : base(input)
    {
        stemmer = new NorwegianLightStemmer(flags);
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                int newlen = stemmer.Stem(termAtt.Buffer(), termAtt.Length);
                termAtt.SetLength(newlen);
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}