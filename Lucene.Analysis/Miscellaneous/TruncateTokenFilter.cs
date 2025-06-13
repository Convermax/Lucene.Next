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
public sealed class TruncateTokenFilter : TokenFilter
{
    private readonly CharTermAttribute termAttribute = AddAttribute(typeof(CharTermAttribute));
    private readonly KeywordAttribute keywordAttr = AddAttribute(typeof(KeywordAttribute));
    private readonly int length;
    public TruncateTokenFilter(TokenStream input, int length) : base(input)
    {
        if (length < 1)
            throw new ArgumentException("length parameter must be a positive number: " + length);
        this.length = length;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (!keywordAttr.IsKeyword() && termAttribute.length() > length)
                termAttribute.SetLength(length);
            return true;
        }
        else
        {
            return false;
        }
    }
}