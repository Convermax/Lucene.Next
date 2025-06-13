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

namespace Lucene.Analysis.Pattern;
public class PatternTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "pattern";
    public static readonly string PATTERN = "pattern";
    public static readonly string GROUP = "group";
    protected readonly Regex pattern;
    protected readonly int group;
    /// <summary>
    /// Creates a new PatternTokenizerFactory
    /// </summary>
    public PatternTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, PATTERN);
        group = GetInt(args, GROUP, -1);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Split the input using configured pattern
    /// </summary>
    public override PatternTokenizer Create(AttributeFactory factory)
    {
        return new PatternTokenizer(factory, pattern, group);
    }
}