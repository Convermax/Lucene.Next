using Lucene.Analysis;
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

namespace Lucene.Analysis.Ngram;
public class EdgeNGramTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "edgeNGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    /// <summary>
    /// Creates a new EdgeNGramTokenizerFactory
    /// </summary>
    public EdgeNGramTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = GetInt(args, "minGramSize", EdgeNGramTokenizer.DEFAULT_MIN_GRAM_SIZE);
        maxGramSize = GetInt(args, "maxGramSize", EdgeNGramTokenizer.DEFAULT_MAX_GRAM_SIZE);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public EdgeNGramTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        return new EdgeNGramTokenizer(factory, minGramSize, maxGramSize);
    }
}