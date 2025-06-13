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

namespace Lucene.Analysis.Sr;
public class SerbianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "serbianNormalization";
    internal readonly string haircut;
    /// <summary>
    /// Creates a new SerbianNormalizationFilterFactory
    /// </summary>
    public SerbianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.haircut = Get(args, "haircut", DummyArrays.AsList("bald", "regular"), "bald");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SerbianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        if (this.haircut.Equals("regular"))
        {
            return new SerbianNormalizationRegularFilter(input);
        }
        else
        {
            return new SerbianNormalizationFilter(input);
        }
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}