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
public class CJKBigramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "cjkBigram";
    internal readonly int flags;
    internal readonly bool outputUnigrams;
    /// <summary>
    /// Creates a new CJKBigramFilterFactory
    /// </summary>
    public CJKBigramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        int flags = 0;
        if (GetBoolean(args, "han", true))
        {
            flags |= CJKBigramFilter.HAN;
        }

        if (GetBoolean(args, "hiragana", true))
        {
            flags |= CJKBigramFilter.HIRAGANA;
        }

        if (GetBoolean(args, "katakana", true))
        {
            flags |= CJKBigramFilter.KATAKANA;
        }

        if (GetBoolean(args, "hangul", true))
        {
            flags |= CJKBigramFilter.HANGUL;
        }

        this.flags = flags;
        this.outputUnigrams = GetBoolean(args, "outputUnigrams", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKBigramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CJKBigramFilter(input, flags, outputUnigrams);
    }
}