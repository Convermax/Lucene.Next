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

namespace Lucene.Analysis.Gl;
public sealed class GalicianStemFilter : TokenFilter
{
    private readonly GalicianStemmer stemmer = new GalicianStemmer();
    private readonly CharTermAttribute termAtt;
    private readonly KeywordAttribute keywordAttr;
    public GalicianStemFilter(TokenStream input) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        keywordAttr = AddAttribute<KeywordAttribute>(typeof(KeywordAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword())
            {
                // this stemmer increases word length by 1: worst case '*çom' -> '*ción'
                int len = termAtt.Length;
                int newlen = stemmer.Stem(termAtt.ResizeBuffer(len + 1), len);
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