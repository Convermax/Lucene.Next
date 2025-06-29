using Lucene.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class KeywordMarkerFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keywordMarker";
    public static readonly string PROTECTED_TOKENS = "protected";
    public static readonly string PATTERN = "pattern";
    private readonly string wordFiles;
    private readonly string stringPattern;
    private readonly bool ignoreCase;
    private Regex pattern;
    private CharArraySet protectedWords;
    /// <summary>
    /// Creates a new KeywordMarkerFilterFactory
    /// </summary>
    public KeywordMarkerFilterFactory(Dictionary<string, string> args) : base(args)
    {
        wordFiles = Get(args, PROTECTED_TOKENS);
        stringPattern = Get(args, PATTERN);
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordMarkerFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (wordFiles != null)
        {
            protectedWords = GetWordSet(loader, wordFiles, ignoreCase);
        }

        if (stringPattern != null)
        {
            pattern = ignoreCase ? new Regex(stringPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled) : new Regex(stringPattern, RegexOptions.Compiled);
        }
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public override TokenStream Create(TokenStream input)
    {
        if (pattern != null)
        {
            input = new PatternKeywordMarkerFilter(input, pattern);
        }

        if (protectedWords != null)
        {
            input = new SetKeywordMarkerFilter(input, protectedWords);
        }

        return input;
    }
}