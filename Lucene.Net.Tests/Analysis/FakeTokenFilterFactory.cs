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

namespace Org.Apache.Lucene.Analysis;
public class FakeTokenFilterFactory : TokenFilterFactory
{
    public static readonly string NAME = "fake";
    /// <summary>
    /// Create a FakeTokenFilterFactory
    /// </summary>
    public FakeTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FakeTokenFilterFactory()
    {
        DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return input;
    }
}