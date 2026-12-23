using J2N.Collections;
using System;
using System.Collections.Generic;

namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiCharFilter"/>.
/// </summary>
/// <remarks>@since 10.6.0</remarks>
public class ThaiCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thai";

    /// <summary>
    /// Default constructor for SPI
    /// </summary>
    public ThaiCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public ThaiCharFilterFactory() : this(new Dictionary<string, string>())
    {
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return new ThaiCharFilter(input);
    }

    public override System.IO.TextReader Normalize(System.IO.TextReader input)
    {
        return Create(input);
    }
}
