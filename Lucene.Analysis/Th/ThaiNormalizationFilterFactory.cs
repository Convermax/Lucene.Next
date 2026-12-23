using J2N.Collections;
using System;
using System.Collections.Generic;

namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiNormalizationFilter"/>.
/// </summary>
/// <remarks>@since 11.0.0</remarks>
public class ThaiNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thaiNormalization";

    /// <summary>
    /// Creates a new ThaiNormalizationFilterFactory
    /// </summary>
    public ThaiNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ThaiNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ThaiNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
