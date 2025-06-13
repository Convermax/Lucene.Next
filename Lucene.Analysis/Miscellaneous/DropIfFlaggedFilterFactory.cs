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
public sealed class DropIfFlaggedFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dropIfFlagged";
    private readonly int dropFlags;
    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    public DropIfFlaggedFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dropFlags = GetInt(args, "dropFlags", 2);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DropIfFlaggedFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DropIfFlaggedFilter(input, dropFlags);
    }
}