using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;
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
public sealed class NorwegianNormalizationFilter : TokenFilter
{
    private readonly ScandinavianNormalizer normalizer;
    public NorwegianNormalizationFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        this.normalizer = new ScandinavianNormalizer(EnumSet<Foldings>.Of(Foldings.AE, Foldings.OE, Foldings.AA));
    }

    private readonly CharTermAttribute charTermAttribute;
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        charTermAttribute.SetLength(normalizer.ProcessToken(charTermAttribute.Buffer(), charTermAttribute.Length));
        return true;
    }
}