using Lucene.Analysis;
using J2N;
using System;
using System.Collections.Generic;

namespace Lucene.Analysis.Sq;

/// <summary>
/// Factory for <see cref="AlbanianNormalizationFilter"/>.
/// </summary>
public class AlbanianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>SPI name</summary>
    public static readonly string NAME = "albanianNormalization";

    /// <summary>Creates a new AlbanianNormalizationFilterFactory</summary>
    public AlbanianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>Default ctor for compatibility with SPI</summary>
    public AlbanianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new AlbanianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
