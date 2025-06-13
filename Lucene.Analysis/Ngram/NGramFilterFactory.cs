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

namespace Lucene.Analysis.Ngram;
public class NGramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "nGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new NGramFilterFactory
    /// </summary>
    public NGramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = RequireInt(args, "minGramSize");
        maxGramSize = RequireInt(args, "maxGramSize");
        preserveOriginal = GetBoolean(args, "preserveOriginal", NGramTokenFilter.DEFAULT_PRESERVE_ORIGINAL);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NGramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new NGramTokenFilter(input, minGramSize, maxGramSize, preserveOriginal);
    }
}