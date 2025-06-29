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

namespace Lucene.Analysis.De;
public sealed class GermanStemFilter : TokenFilter
{
    /// <summary>
    /// The actual token in the input stream.
    /// </summary>
    private GermanStemmer stemmer = new GermanStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a {@link GermanStemFilter} instance
    /// </summary>
    /// <param name = "in">the source {@link TokenStream}</param>
    public GermanStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    /// <summary>
    /// </summary>
    /// <returns>Returns true for next token in the stream, or false at EOS</returns>
    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string term = termAtt.ToString();
            if (!keywordAttr.IsKeyword())
            {
                string s = stemmer.Stem(term);
                // If not stemmed, don't waste the time adjusting the token.
                if ((s != null) && !s.Equals(term))
                    termAtt.SetEmpty().Append(s);
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Set a alternative/custom {@link GermanStemmer} for this filter.
    /// </summary>
    public void SetStemmer(GermanStemmer stemmer)
    {
        if (stemmer != null)
        {
            this.stemmer = stemmer;
        }
    }
}