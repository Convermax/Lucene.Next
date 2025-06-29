using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Miscellaneous;
[IgnoreRandomChains(reason: "requires a special encoded token value, so it may fail with random data")]
public sealed class DelimitedTermFrequencyTokenFilter : TokenFilter
{
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    private readonly CharTermAttribute termAtt;
    private readonly TermFrequencyAttribute tfAtt;
    public DelimitedTermFrequencyTokenFilter(TokenStream input) : this(input, DEFAULT_DELIMITER)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        tfAtt = AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
    }

    public DelimitedTermFrequencyTokenFilter(TokenStream input, char delimiter) : base(input)
    {
        this.delimiter = delimiter;
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer();
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                if (buffer[i] == delimiter)
                {
                    // simply set a new length
                    termAtt.SetLength(i);
                    i++;
                    tfAtt.SetTermFrequency(ArrayUtil.ParseInt(buffer, i, length - i));
                    return true;
                }
            }

            return true;
        }

        return false;
    }
}