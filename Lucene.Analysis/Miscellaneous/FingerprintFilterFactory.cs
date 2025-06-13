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
public class FingerprintFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "fingerprint";
    public static readonly string MAX_OUTPUT_TOKEN_SIZE_KEY = "maxOutputTokenSize";
    public static readonly string SEPARATOR_KEY = "separator";
    internal readonly int maxOutputTokenSize;
    internal readonly char separator;
    /// <summary>
    /// Creates a new FingerprintFilterFactory
    /// </summary>
    public FingerprintFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxOutputTokenSize = GetInt(args, MAX_OUTPUT_TOKEN_SIZE_KEY, FingerprintFilter.DEFAULT_MAX_OUTPUT_TOKEN_SIZE);
        separator = GetChar(args, SEPARATOR_KEY, FingerprintFilter.DEFAULT_SEPARATOR);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FingerprintFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FingerprintFilter(input, maxOutputTokenSize, separator);
    }
}