using Lucene.Analysis;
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
public class DelimitedTermFrequencyTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "delimitedTermFrequency";
    public static readonly string DELIMITER_ATTR = "delimiter";
    private readonly char delimiter;
    /// <summary>
    /// Creates a new DelimitedPayloadTokenFilterFactory
    /// </summary>
    public DelimitedTermFrequencyTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        delimiter = GetChar(args, DELIMITER_ATTR, DelimitedTermFrequencyTokenFilter.DEFAULT_DELIMITER);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DelimitedTermFrequencyTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override DelimitedTermFrequencyTokenFilter Create(TokenStream input)
    {
        return new DelimitedTermFrequencyTokenFilter(input, delimiter);
    }
}