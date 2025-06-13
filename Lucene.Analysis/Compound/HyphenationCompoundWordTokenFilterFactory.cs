using Lucene.Analysis;
using Lucene.Analysis.Compound.Hyphenation;
using Lucene.Util;
using Org.Xml.Sax;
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
public class HyphenationCompoundWordTokenFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hyphenationCompoundWord";
    private CharArraySet dictionary;
    private HyphenationTree hyphenator;
    private readonly string dictFile;
    private readonly string hypFile;
    private readonly string encoding;
    private readonly int minWordSize;
    private readonly int minSubwordSize;
    private readonly int maxSubwordSize;
    private readonly bool onlyLongestMatch;
    private readonly bool noSubMatches;
    private readonly bool noOverlappingMatches;
    /// <summary>
    /// Creates a new HyphenationCompoundWordTokenFilterFactory
    /// </summary>
    public HyphenationCompoundWordTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Get(args, "dictionary");
        encoding = Get(args, "encoding");
        hypFile = Require(args, "hyphenator");
        minWordSize = GetInt(args, "minWordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE);
        minSubwordSize = GetInt(args, "minSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE);
        maxSubwordSize = GetInt(args, "maxSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE);
        onlyLongestMatch = GetBoolean(args, "onlyLongestMatch", false);
        noSubMatches = GetBoolean(args, "noSubMatches", false);
        noOverlappingMatches = GetBoolean(args, "noOverlappingMatches", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HyphenationCompoundWordTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        System.IO.Stream stream = null;
        try
        {
            if (dictFile != null)
                dictionary = GetWordSet(loader, dictFile, false);
            // TODO: Broken, because we cannot resolve real system id
            // ResourceLoader should also supply method like ClassLoader to get resource URL
            stream = loader.OpenResource(hypFile);
            InputSource @is = new InputSource(stream);
            // if it's null let xml parser decide
            @is.SetEncoding(encoding);
            @is.SetSystemId(hypFile);
            hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(stream);
        }
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new HyphenationCompoundWordTokenFilter(input, hyphenator, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatch, noSubMatches, noOverlappingMatches);
    }
}