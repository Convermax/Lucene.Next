using static Lucene.Analysis.Standard.StandardTokenizer;
using Lucene.Analysis;
using Lucene.Analysis.Util;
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
public class WhitespaceTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "whitespace";
    public static readonly string RULE_JAVA = "java";
    public static readonly string RULE_UNICODE = "unicode";
    private static readonly Collection<string> RULE_NAMES = DummyArrays.AsList(RULE_JAVA, RULE_UNICODE);
    private readonly string rule;
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new WhitespaceTokenizerFactory
    /// </summary>
    public WhitespaceTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        rule = Get(args, "rule", RULE_NAMES, RULE_JAVA);
        maxTokenLen = GetInt(args, "maxTokenLen", CharTokenizer.DEFAULT_MAX_WORD_LEN);
        if (maxTokenLen > MAX_TOKEN_LENGTH_LIMIT || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + maxTokenLen);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public WhitespaceTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        switch (rule)
        {
            case RULE_JAVA:
                return new WhitespaceTokenizer(factory, maxTokenLen);
            case RULE_UNICODE:
                return new UnicodeWhitespaceTokenizer(factory, maxTokenLen);
            default:
                throw new InvalidOperationException();
                break;
        }
    }
}