using Lucene.Analysis;
using Lucene.Analysis.Fr;
using Lucene.Util;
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

namespace Lucene.Analysis.Util;
public class ElisionFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "elision";
    private readonly string articlesFile;
    private readonly bool ignoreCase;
    private CharArraySet articles;
    /// <summary>
    /// Creates a new ElisionFilterFactory
    /// </summary>
    public ElisionFilterFactory(Dictionary<string, string> args) : base(args)
    {
        articlesFile = Get(args, "articles");
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ElisionFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (articlesFile == null)
        {
            articles = FrenchAnalyzer.DEFAULT_ARTICLES;
        }
        else
        {
            articles = GetWordSet(loader, articlesFile, ignoreCase);
        }
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ElisionFilter(input, articles);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}