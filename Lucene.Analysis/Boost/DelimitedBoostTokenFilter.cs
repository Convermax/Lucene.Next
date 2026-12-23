using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Search;
using Lucene.Util;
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
using System.Globalization;

namespace Lucene.Analysis.Boost;
[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedBoostTokenFilter : TokenFilter
{
    private readonly char delimiter;
    private readonly CharTermAttribute termAtt;
    private readonly BoostAttribute boostAtt;
    public DelimitedBoostTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        this.delimiter = delimiter;
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        boostAtt = AddAttribute<BoostAttribute>(typeof(BoostAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                if (buffer[i] == delimiter)
                {
                    float boost = float.Parse(new string (buffer, i + 1, (length - (i + 1))), System.Globalization.CultureInfo.InvariantCulture);
                    boostAtt.SetBoost(boost);
                    termAtt.SetLength(i);
                    return true;
                }
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}