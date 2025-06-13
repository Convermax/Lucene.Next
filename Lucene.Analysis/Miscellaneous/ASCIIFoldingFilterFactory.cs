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
public class ASCIIFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "asciiFolding";
    private static readonly string PRESERVE_ORIGINAL = "preserveOriginal";
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new ASCIIFoldingFilterFactory
    /// </summary>
    public ASCIIFoldingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        preserveOriginal = GetBoolean(args, PRESERVE_ORIGINAL, false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ASCIIFoldingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ASCIIFoldingFilter(input, preserveOriginal);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        // The main use-case for using preserveOriginal is to match regardless of
        // case and to give better scores to exact matches. Since most multi-term
        // queries return constant scores anyway, for normalization we
        // emit only the folded token
        return new ASCIIFoldingFilter(input, false);
    }
}