using Lucene.Analysis;
using Lucene.Store;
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

namespace Lucene.Analysis.Hunspell;
public class HunspellStemFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hunspellStem";
    private static readonly string PARAM_DICTIONARY = "dictionary";
    private static readonly string PARAM_AFFIX = "affix";
    private static readonly string PARAM_IGNORE_CASE = "ignoreCase";
    private static readonly string PARAM_LONGEST_ONLY = "longestOnly";
    private readonly string dictionaryFiles;
    private readonly string affixFile;
    private readonly bool ignoreCase;
    private readonly bool longestOnly;
    private Dictionary dictionary;
    /// <summary>
    /// Creates a new HunspellStemFilterFactory
    /// </summary>
    public HunspellStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictionaryFiles = Require(args, PARAM_DICTIONARY);
        affixFile = Get(args, PARAM_AFFIX);
        ignoreCase = GetBoolean(args, PARAM_IGNORE_CASE, false);
        longestOnly = GetBoolean(args, PARAM_LONGEST_ONLY, false);
        // this isnt necessary: we properly load all dictionaries.
        // but recognize and ignore for back compat
        GetBoolean(args, "strictAffixParsing", true);
        // this isn't necessary: multi-stage stripping is fixed and
        // flags like COMPLEXPREFIXES in the data itself control this.
        // but recognize and ignore for back compat
        GetInt(args, "recursionCap", 0);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HunspellStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        string[] dicts = dictionaryFiles.SplitJava(",");
        System.IO.Stream affix = null;
        IList<System.IO.Stream> dictionaries = new List<Stream>();
        try
        {
            dictionaries = new List<Stream>();
            foreach (string file in dicts)
            {
                dictionaries.Add(loader.OpenResource(file));
            }

            affix = loader.OpenResource(affixFile);
            System.IO.DirectoryInfo tempPath = Files.CreateTempDirectory(Dictionary.GetDefaultTempDir(), "Hunspell");
            try
            {
                using (Lucene.Store.Directory tempDir = FSDirectory.Open(tempPath))
                {
                    this.dictionary = new Dictionary(tempDir, "hunspell", affix, dictionaries, ignoreCase);
                }
            }
            finally
            {
                IOUtils.Rm(tempPath);
            }
        }
        catch (ParseException e)
        {
            throw new System.IO.IOException("Unable to load hunspell data! [dictionary=" + dictionaries + ",affix=" + affixFile + "]", e);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affix);
            IOUtils.CloseWhileHandlingException(dictionaries);
        }
    }

    public override TokenStream Create(TokenStream tokenStream)
    {
        return new HunspellStemFilter(tokenStream, dictionary, true, longestOnly);
    }
}