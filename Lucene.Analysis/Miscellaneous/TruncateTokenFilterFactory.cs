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

namespace Lucene.Analysis.Miscellaneous;
public class TruncateTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "truncate";
    public static readonly string PREFIX_LENGTH_KEY = "prefixLength";
    private readonly int prefixLength;
    public TruncateTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        prefixLength = int.Parse(Get(args, PREFIX_LENGTH_KEY, "5"));
        if (prefixLength < 1)
            throw new ArgumentException(PREFIX_LENGTH_KEY + " parameter must be a positive number: " + prefixLength);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameter(s): " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TruncateTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TruncateTokenFilter(input, prefixLength);
    }
}