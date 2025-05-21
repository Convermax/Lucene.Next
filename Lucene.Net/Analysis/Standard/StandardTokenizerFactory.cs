using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis.Standard;
public class StandardTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "standard";
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new StandardTokenizerFactory
    /// </summary>
    public StandardTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenLength = GetInt(args, "maxTokenLength", StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StandardTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override StandardTokenizer Create(AttributeFactory factory)
    {
        StandardTokenizer tokenizer = new StandardTokenizer(factory);
        tokenizer.SetMaxTokenLength(maxTokenLength);
        return tokenizer;
    }
}