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

namespace Lucene.Analysis.Pattern;
public class PatternReplaceFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternReplace";
    internal readonly Regex pattern;
    internal readonly string replacement;
    internal readonly bool replaceAll;
    internal readonly bool ignoreKeywords;
    /// <summary>
    /// Creates a new PatternReplaceFilterFactory
    /// </summary>
    public PatternReplaceFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        replacement = Get(args, "replacement");
        replaceAll = "all".Equals(Get(args, "replace", DummyArrays.AsList("all", "first"), "all"));
        ignoreKeywords = GetBoolean(args, "ignoreKeywords", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternReplaceFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PatternReplaceFilter Create(TokenStream input)
    {
        return new PatternReplaceFilter(input, pattern, replacement, replaceAll, ignoreKeywords);
    }
}