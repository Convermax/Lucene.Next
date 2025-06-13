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

namespace Lucene.Analysis.Compound;
public class DictionaryCompoundWordTokenFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dictionaryCompoundWord";
    private CharArraySet dictionary;
    private readonly string dictFile;
    private readonly int minWordSize;
    private readonly int minSubwordSize;
    private readonly int maxSubwordSize;
    private readonly bool onlyLongestMatch;
    /// <summary>
    /// Creates a new DictionaryCompoundWordTokenFilterFactory
    /// </summary>
    public DictionaryCompoundWordTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Require(args, "dictionary");
        minWordSize = GetInt(args, "minWordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE);
        minSubwordSize = GetInt(args, "minSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE);
        maxSubwordSize = GetInt(args, "maxSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE);
        onlyLongestMatch = GetBoolean(args, "onlyLongestMatch", true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DictionaryCompoundWordTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        dictionary = base.GetWordSet(loader, dictFile, false);
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the dictionary is null, it means it was empty
        if (dictionary == null)
        {
            return input;
        }

        return new DictionaryCompoundWordTokenFilter(input, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatch);
    }
}