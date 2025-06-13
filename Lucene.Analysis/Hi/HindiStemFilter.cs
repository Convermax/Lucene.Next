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

namespace Lucene.Analysis.Hi;
public sealed class HindiStemFilter : TokenFilter
{
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    private readonly KeywordAttribute keywordAtt = AddAttribute(typeof(KeywordAttribute));
    private readonly HindiStemmer stemmer = new HindiStemmer();
    public HindiStemFilter(TokenStream input) : base(input)
    {
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAtt.IsKeyword())
                termAtt.SetLength(stemmer.Stem(termAtt.Buffer(), termAtt.length()));
            return true;
        }
        else
        {
            return false;
        }
    }
}