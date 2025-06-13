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

namespace Lucene.Analysis.Cjk;
public class CJKWidthCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "cjkWidth";
    /// <summary>
    /// Creates a new CJKWidthCharFilterFactory
    /// </summary>
    public CJKWidthCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKWidthCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return new CJKWidthCharFilter(input);
    }

    public override System.IO.TextReader Normalize(System.IO.TextReader input)
    {
        return Create(input);
    }
}