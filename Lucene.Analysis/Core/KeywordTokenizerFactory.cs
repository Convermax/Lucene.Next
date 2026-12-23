using static Lucene.Analysis.Standard.StandardTokenizer;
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

namespace Lucene.Analysis.Core;
public class KeywordTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keyword";
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new KeywordTokenizerFactory
    /// </summary>
    public KeywordTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenLen = GetInt(args, "maxTokenLen", KeywordTokenizer.DEFAULT_BUFFER_SIZE);
        if (maxTokenLen > MAX_TOKEN_LENGTH_LIMIT || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + maxTokenLen);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override KeywordTokenizer Create(AttributeFactory factory)
    {
        return new KeywordTokenizer(factory, maxTokenLen);
    }
}