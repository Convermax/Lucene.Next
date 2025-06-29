using Lucene.Analysis;
using static Lucene.Analysis.Synonym.Word2vec.Word2VecSynonymProviderFactory;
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

namespace Lucene.Analysis.Synonym.Word2vec;
public class Word2VecSynonymFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "Word2VecSynonym";
    public static readonly int DEFAULT_MAX_SYNONYMS_PER_TERM = 5;
    public static readonly float DEFAULT_MIN_ACCEPTED_SIMILARITY = 0.8F;
    private readonly int maxSynonymsPerTerm;
    private readonly float minAcceptedSimilarity;
    private readonly Word2VecSupportedFormats format;
    private readonly string word2vecModelFileName;
    private Word2VecSynonymProvider synonymProvider;
    public Word2VecSynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.maxSynonymsPerTerm = GetInt(args, "maxSynonymsPerTerm", DEFAULT_MAX_SYNONYMS_PER_TERM);
        this.minAcceptedSimilarity = GetFloat(args, "minAcceptedSimilarity", DEFAULT_MIN_ACCEPTED_SIMILARITY);
        this.word2vecModelFileName = Require(args, "model");
        string modelFormat = Get(args, "format", "dl4j").ToUpperCase(Locale.ROOT);
        try
        {
            this.format = Enum.Parse<Word2VecSupportedFormats>(modelFormat);
        }
        catch (ArgumentException exc)
        {
            throw new ArgumentException("Model format '" + modelFormat + "' not supported", exc);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }

        if (minAcceptedSimilarity <= 0 || minAcceptedSimilarity > 1)
        {
            throw new ArgumentException("minAcceptedSimilarity must be in the range (0, 1]. Found: " + minAcceptedSimilarity);
        }

        if (maxSynonymsPerTerm <= 0)
        {
            throw new ArgumentException("maxSynonymsPerTerm must be a positive integer greater than 0. Found: " + maxSynonymsPerTerm);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public Word2VecSynonymFilterFactory()
    {
        throw DefaultCtorException();
    }

    internal virtual Word2VecSynonymProvider GetSynonymProvider()
    {
        return this.synonymProvider;
    }

    public override TokenStream Create(TokenStream input)
    {
        return synonymProvider == null ? input : new Word2VecSynonymFilter(input, synonymProvider, maxSynonymsPerTerm, minAcceptedSimilarity);
    }

    public virtual void Inform(ResourceLoader loader)
    {
        this.synonymProvider = Word2VecSynonymProviderFactory.GetSynonymProvider(loader, word2vecModelFileName, format);
    }
}