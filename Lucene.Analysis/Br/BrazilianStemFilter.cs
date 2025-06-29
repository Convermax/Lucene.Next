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

namespace Lucene.Analysis.Br;
public sealed class BrazilianStemFilter : TokenFilter
{
    /// <summary>
    /// {@link BrazilianStemmer} in use by this filter.
    /// </summary>
    private BrazilianStemmer stemmer = new BrazilianStemmer();
    private HashSet<object> exclusions = null;
    private readonly CharTermAttribute termAtt ;
    private readonly KeywordAttribute keywordAttr;
    /// <summary>
    /// Creates a new BrazilianStemFilter
    /// </summary>
    /// <param name = "in">the source {@link TokenStream}</param>
    public BrazilianStemFilter(TokenStream @in) : base(@in)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string term = termAtt.ToString();
            // Check the exclusion table.
            if (!keywordAttr.IsKeyword() && (exclusions == null || !exclusions.Contains(term)))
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
}