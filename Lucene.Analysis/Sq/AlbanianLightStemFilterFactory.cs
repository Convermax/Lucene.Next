using Lucene.Analysis;
using J2N;
using System;
using System.Collections.Generic;

namespace Lucene.Analysis.Sq;

/// <summary>
/// Factory for <see cref="AlbanianLightStemFilter"/>.
/// </summary>
public class AlbanianLightStemFilterFactory : TokenFilterFactory
{
    /// <summary>SPI name</summary>
    public static readonly string NAME = "albanianLightStem";

    /// <summary>Creates a new AlbanianLightStemFilterFactory</summary>
    public AlbanianLightStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>Default ctor for compatibility with SPI</summary>
    public AlbanianLightStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new AlbanianLightStemFilter(input);
    }
}
