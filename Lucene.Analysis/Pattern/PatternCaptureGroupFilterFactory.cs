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
public class PatternCaptureGroupFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "patternCaptureGroup";
    private readonly Regex pattern;
    private readonly bool preserveOriginal;
    public PatternCaptureGroupFilterFactory(Dictionary<string, string> args) : base(args)
    {
        pattern = GetPattern(args, "pattern");
        preserveOriginal = args.ContainsKey("preserve_original") ? bool.Parse(args["preserve_original"]) : true;
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PatternCaptureGroupFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PatternCaptureGroupTokenFilter Create(TokenStream input)
    {
        return new PatternCaptureGroupTokenFilter(input, preserveOriginal, pattern);
    }
}