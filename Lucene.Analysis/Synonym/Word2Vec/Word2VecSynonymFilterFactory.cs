using Lucene.Util;
using static Lucene.Analysis.Synonym.Word2Vec.Word2VecSynonymProviderFactory;

namespace Lucene.Analysis.Synonym.Word2Vec;

/// <summary>
/// Factory for <see cref="Word2VecSynonymFilter"/>.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class Word2VecSynonymFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "Word2VecSynonym";
    public static readonly int DefaultMaxSynonymsPerTerm = 5;
    public static readonly float DefaultMinAcceptedSimilarity = 0.8F;
    private readonly int maxSynonymsPerTerm;
    private readonly float minAcceptedSimilarity;
    private readonly Word2VecSupportedFormats format;
    private readonly string word2vecModelFileName;
    private Word2VecSynonymProvider synonymProvider;
    public Word2VecSynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.maxSynonymsPerTerm = GetInt(args, "maxSynonymsPerTerm", DefaultMaxSynonymsPerTerm);
        this.minAcceptedSimilarity = GetFloat(args, "minAcceptedSimilarity", DefaultMinAcceptedSimilarity);
        this.word2vecModelFileName = Require(args, "model");
        string modelFormat = Get(args, "format", "dl4j").ToUpperCase(Locale.Root);
        try
        {
            this.format = EnumUtils.ValueOf<Word2VecSupportedFormats>(modelFormat);
        }
        catch (ArgumentException exc)
        {
            throw new ArgumentException("Model format '" + modelFormat + "' not supported", exc);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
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

    public virtual void Inform(IResourceLoader loader)
    {
        this.synonymProvider = Word2VecSynonymProviderFactory.GetSynonymProvider(loader, word2vecModelFileName, format);
    }
}
