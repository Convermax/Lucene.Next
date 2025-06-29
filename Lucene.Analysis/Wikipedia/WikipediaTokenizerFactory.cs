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

namespace Lucene.Analysis.Wikipedia;
public class WikipediaTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "wikipedia";
    public static readonly string TOKEN_OUTPUT = "tokenOutput";
    public static readonly string UNTOKENIZED_TYPES = "untokenizedTypes";
    protected readonly int tokenOutput;
    protected ISet<string> untokenizedTypes;
    /// <summary>
    /// Creates a new WikipediaTokenizerFactory
    /// </summary>
    public WikipediaTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        tokenOutput = GetInt(args, TOKEN_OUTPUT, WikipediaTokenizer.TOKENS_ONLY);
        untokenizedTypes = GetSet(args, UNTOKENIZED_TYPES);
        if (untokenizedTypes == null)
        {
            untokenizedTypes = Collections.EmptySet<string>();
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public WikipediaTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override WikipediaTokenizer Create(AttributeFactory factory)
    {
        return new WikipediaTokenizer(factory, tokenOutput, untokenizedTypes);
    }
}