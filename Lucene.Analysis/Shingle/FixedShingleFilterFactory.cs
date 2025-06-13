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

namespace Lucene.Analysis.Shingle;
public class FixedShingleFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "fixedShingle";
    private readonly int shingleSize;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    public FixedShingleFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.shingleSize = GetInt(args, "shingleSize", 2);
        this.tokenSeparator = Get(args, "tokenSeparator", " ");
        this.fillerToken = Get(args, "fillerToken", "_");
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FixedShingleFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FixedShingleFilter(input, shingleSize, tokenSeparator, fillerToken);
    }
}