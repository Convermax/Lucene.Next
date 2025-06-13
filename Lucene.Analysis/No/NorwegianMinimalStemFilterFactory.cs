using static Lucene.Analysis.No.NorwegianLightStemmer;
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

namespace Lucene.Analysis.No;
public class NorwegianMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "norwegianMinimalStem";
    private readonly int flags;
    /// <summary>
    /// Creates a new NorwegianMinimalStemFilterFactory
    /// </summary>
    public NorwegianMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        string variant = Get(args, "variant");
        if (variant == null || "nb".Equals(variant))
        {
            flags = BOKMAAL;
        }
        else if ("nn".Equals(variant))
        {
            flags = NYNORSK;
        }
        else if ("no".Equals(variant))
        {
            flags = BOKMAAL | NYNORSK;
        }
        else
        {
            throw new ArgumentException("invalid variant: " + variant);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NorwegianMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new NorwegianMinimalStemFilter(input, flags);
    }
}