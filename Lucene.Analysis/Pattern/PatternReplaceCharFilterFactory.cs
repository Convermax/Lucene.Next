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
public class PatternReplaceCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternReplace";
    private readonly Regex pattern;
    private readonly string replacement;
    /// <summary>
    /// Creates a new PatternReplaceCharFilterFactory
    /// </summary>
    public PatternReplaceCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        replacement = Get(args, "replacement", "");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternReplaceCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return new PatternReplaceCharFilter(pattern, replacement, input);
    }

    public override System.IO.TextReader Normalize(System.IO.TextReader input)
    {
        return Create(input);
    }
}