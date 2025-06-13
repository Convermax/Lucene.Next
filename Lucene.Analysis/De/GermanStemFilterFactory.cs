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

namespace Lucene.Analysis.De;
public class GermanStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "germanStem";
    /// <summary>
    /// Creates a new GermanStemFilterFactory
    /// </summary>
    public GermanStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GermanStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override GermanStemFilter Create(TokenStream @in)
    {
        return new GermanStemFilter(@in);
    }
}