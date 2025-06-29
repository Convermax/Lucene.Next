using Lucene.Analysis;
using Lucene.Analysis.Miscellaneous;
using Lucene.Util;
using Snowball;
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

namespace Lucene.Analysis.Snowball;
public class SnowballPorterFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "snowballPorter";
    public static readonly string PROTECTED_TOKENS = "protected";
    private readonly string language;
    private readonly string wordFiles;
    private Type stemClass;
    private CharArraySet protectedWords = null;
    /// <summary>
    /// Creates a new SnowballPorterFilterFactory
    /// </summary>
    public SnowballPorterFilterFactory(Dictionary<string, string> args) : base(args)
    {
        string lang = Get(args, "language", "English");
        // it was called "German2" for eons, but snowball folded it into "German" and deleted "German2"
        // for now, don't annoy our users...
        if (lang.Equals("German2"))
        {
            lang = "German";
        }

        language = lang;
        wordFiles = Get(args, PROTECTED_TOKENS);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SnowballPorterFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        string className = "org.tartarus.snowball.ext." + language + "Stemmer";
        stemClass = loader.NewInstance<global::Snowball.Stemmer>(className, typeof(global::Snowball.Stemmer)).GetType();
        if (wordFiles != null)
        {
            protectedWords = GetWordSet(loader, wordFiles, false);
        }
    }

    public override TokenFilter Create(TokenStream input)
    {
        global::Snowball.Stemmer program;
        try
        {
            program = stemClass.GetConstructor().NewInstance<global::Snowball.Stemmer>();
        }
        catch (Exception e)
        {
            throw new Exception("Error instantiating stemmer for language " + language + "from class " + stemClass, e);
        }

        if (protectedWords != null)
            input = new SetKeywordMarkerFilter(input, protectedWords);
        return new SnowballFilter(input, program);
    }
}