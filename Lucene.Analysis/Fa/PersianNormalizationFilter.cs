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

namespace Lucene.Analysis.Fa;
public sealed class PersianNormalizationFilter : TokenFilter
{
    private readonly PersianNormalizer normalizer = new PersianNormalizer();
    private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
    public PersianNormalizationFilter(TokenStream input) : base(input)
    {
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            int newlen = normalizer.Normalize(termAtt.Buffer(), termAtt.length());
            termAtt.SetLength(newlen);
            return true;
        }

        return false;
    }
}