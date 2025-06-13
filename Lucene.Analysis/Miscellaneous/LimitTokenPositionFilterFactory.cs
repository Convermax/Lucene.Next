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
public class LimitTokenPositionFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "limitTokenPosition";
    public static readonly string MAX_TOKEN_POSITION_KEY = "maxTokenPosition";
    public static readonly string CONSUME_ALL_TOKENS_KEY = "consumeAllTokens";
    internal readonly int maxTokenPosition;
    internal readonly bool consumeAllTokens;
    /// <summary>
    /// Creates a new LimitTokenPositionFilterFactory
    /// </summary>
    public LimitTokenPositionFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenPosition = RequireInt(args, MAX_TOKEN_POSITION_KEY);
        consumeAllTokens = GetBoolean(args, CONSUME_ALL_TOKENS_KEY, false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LimitTokenPositionFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new LimitTokenPositionFilter(input, maxTokenPosition, consumeAllTokens);
    }
}