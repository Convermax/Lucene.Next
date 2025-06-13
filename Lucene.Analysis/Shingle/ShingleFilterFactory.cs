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
public class ShingleFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "shingle";
    private readonly int minShingleSize;
    private readonly int maxShingleSize;
    private readonly bool outputUnigrams;
    private readonly bool outputUnigramsIfNoShingles;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    /// <summary>
    /// Creates a new ShingleFilterFactory
    /// </summary>
    public ShingleFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxShingleSize = GetInt(args, "maxShingleSize", ShingleFilter.DEFAULT_MAX_SHINGLE_SIZE);
        if (maxShingleSize < 2)
        {
            throw new ArgumentException("Invalid maxShingleSize (" + maxShingleSize + ") - must be at least 2");
        }

        minShingleSize = GetInt(args, "minShingleSize", ShingleFilter.DEFAULT_MIN_SHINGLE_SIZE);
        if (minShingleSize < 2)
        {
            throw new ArgumentException("Invalid minShingleSize (" + minShingleSize + ") - must be at least 2");
        }

        if (minShingleSize > maxShingleSize)
        {
            throw new ArgumentException("Invalid minShingleSize (" + minShingleSize + ") - must be no greater than maxShingleSize (" + maxShingleSize + ")");
        }

        outputUnigrams = GetBoolean(args, "outputUnigrams", true);
        outputUnigramsIfNoShingles = GetBoolean(args, "outputUnigramsIfNoShingles", false);
        tokenSeparator = Get(args, "tokenSeparator", ShingleFilter.DEFAULT_TOKEN_SEPARATOR);
        fillerToken = Get(args, "fillerToken", ShingleFilter.DEFAULT_FILLER_TOKEN);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ShingleFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ShingleFilter Create(TokenStream input)
    {
        ShingleFilter r = new ShingleFilter(input, minShingleSize, maxShingleSize);
        r.SetOutputUnigrams(outputUnigrams);
        r.SetOutputUnigramsIfNoShingles(outputUnigramsIfNoShingles);
        r.SetTokenSeparator(tokenSeparator);
        r.SetFillerToken(fillerToken);
        return r;
    }
}