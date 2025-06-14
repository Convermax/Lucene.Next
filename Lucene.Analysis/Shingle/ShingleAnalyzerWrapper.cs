using Lucene.Analysis;
using Lucene.Analysis.Standard;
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
public sealed class ShingleAnalyzerWrapper : AnalyzerWrapper
{
    private readonly Analyzer @delegate;
    private readonly int maxShingleSize;
    private readonly int minShingleSize;
    private readonly string tokenSeparator;
    private readonly bool outputUnigrams;
    private readonly bool outputUnigramsIfNoShingles;
    private readonly string fillerToken;
    public ShingleAnalyzerWrapper(Analyzer defaultAnalyzer) : this(defaultAnalyzer, ShingleFilter.DEFAULT_MAX_SHINGLE_SIZE)
    {
    }

    public ShingleAnalyzerWrapper(Analyzer defaultAnalyzer, int maxShingleSize) : this(defaultAnalyzer, ShingleFilter.DEFAULT_MIN_SHINGLE_SIZE, maxShingleSize)
    {
    }

    public ShingleAnalyzerWrapper(Analyzer defaultAnalyzer, int minShingleSize, int maxShingleSize) : this(defaultAnalyzer, minShingleSize, maxShingleSize, ShingleFilter.DEFAULT_TOKEN_SEPARATOR, true, false, ShingleFilter.DEFAULT_FILLER_TOKEN)
    {
    }

    /// <summary>
    /// Creates a new ShingleAnalyzerWrapper
    /// </summary>
    /// <param name = "delegate">Analyzer whose TokenStream is to be filtered</param>
    /// <param name = "minShingleSize">Min shingle (token ngram) size</param>
    /// <param name = "maxShingleSize">Max shingle size</param>
    /// <param name = "tokenSeparator">Used to separate input stream tokens in output shingles</param>
    /// <param name = "outputUnigrams">Whether or not the filter shall pass the original tokens to the output
    ///     stream</param>
    /// <param name = "outputUnigramsIfNoShingles">Overrides the behavior of outputUnigrams==false for those
    ///     times when no shingles are available (because there are fewer than minShingleSize tokens in
    ///     the input stream)? Note that if outputUnigrams==true, then unigrams are always output,
    ///     regardless of whether any shingles are available.</param>
    /// <param name = "fillerToken">filler token to use when positionIncrement is more than 1</param>
    public ShingleAnalyzerWrapper(Analyzer @delegate, int minShingleSize, int maxShingleSize, string tokenSeparator, bool outputUnigrams, bool outputUnigramsIfNoShingles, string fillerToken) : base(@delegate.GetReuseStrategy())
    {
        this.@delegate = @delegate;
        if (maxShingleSize < 2)
        {
            throw new ArgumentException("Max shingle size must be >= 2");
        }

        this.maxShingleSize = maxShingleSize;
        if (minShingleSize < 2)
        {
            throw new ArgumentException("Min shingle size must be >= 2");
        }

        if (minShingleSize > maxShingleSize)
        {
            throw new ArgumentException("Min shingle size must be <= max shingle size");
        }

        this.minShingleSize = minShingleSize;
        this.tokenSeparator = (tokenSeparator == null ? "" : tokenSeparator);
        this.outputUnigrams = outputUnigrams;
        this.outputUnigramsIfNoShingles = outputUnigramsIfNoShingles;
        this.fillerToken = fillerToken;
    }

    /// <summary>
    /// Wraps {@link StandardAnalyzer}.
    /// </summary>
    public ShingleAnalyzerWrapper() : this(ShingleFilter.DEFAULT_MIN_SHINGLE_SIZE, ShingleFilter.DEFAULT_MAX_SHINGLE_SIZE)
    {
    }

    /// <summary>
    /// Wraps {@link StandardAnalyzer}.
    /// </summary>
    public ShingleAnalyzerWrapper(int minShingleSize, int maxShingleSize) : this(new StandardAnalyzer(), minShingleSize, maxShingleSize)
    {
    }

    /// <summary>
    /// The max shingle (token ngram) size
    /// </summary>
    /// <returns>The max shingle (token ngram) size</returns>
    public int GetMaxShingleSize()
    {
        return maxShingleSize;
    }

    /// <summary>
    /// The min shingle (token ngram) size
    /// </summary>
    /// <returns>The min shingle (token ngram) size</returns>
    public int GetMinShingleSize()
    {
        return minShingleSize;
    }

    public string GetTokenSeparator()
    {
        return tokenSeparator;
    }

    public bool IsOutputUnigrams()
    {
        return outputUnigrams;
    }

    public bool IsOutputUnigramsIfNoShingles()
    {
        return outputUnigramsIfNoShingles;
    }

    public string GetFillerToken()
    {
        return fillerToken;
    }

    protected override Analyzer GetWrappedAnalyzer(string fieldName)
    {
        return @delegate;
    }

    protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
    {
        ShingleFilter filter = new ShingleFilter(components.GetTokenStream(), minShingleSize, maxShingleSize);
        filter.SetMinShingleSize(minShingleSize);
        filter.SetMaxShingleSize(maxShingleSize);
        filter.SetTokenSeparator(tokenSeparator);
        filter.SetOutputUnigrams(outputUnigrams);
        filter.SetOutputUnigramsIfNoShingles(outputUnigramsIfNoShingles);
        filter.SetFillerToken(fillerToken);
        return new TokenStreamComponents(components.GetSource(), filter);
    }
}