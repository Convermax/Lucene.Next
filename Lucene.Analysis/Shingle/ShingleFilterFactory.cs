namespace Lucene.Analysis.Shingle;

/// <summary>
/// Factory for <see cref="ShingleFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_shingle" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ShingleFilterFactory" minShingleSize="2" maxShingleSize="2"
///             outputUnigrams="true" outputUnigramsIfNoShingles="false" tokenSeparator=" " fillerToken="_"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ShingleFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "shingle";
    private readonly int minShingleSize;
    private readonly int maxShingleSize;
    private readonly bool outputUnigrams;
    private readonly bool outputUnigramsIfNoShingles;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    /// <summary>
    /// Creates a new ShingleFilterFactory
    /// </summary>
    public ShingleFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxShingleSize = GetInt(args, "maxShingleSize", ShingleFilter.DEFAULT_MAX_SHINGLE_SIZE);
        if (maxShingleSize < 2)
        {
            throw new ArgumentException("Invalid maxShingleSize (" + maxShingleSize + ") - must be at least 2");
        }

        minShingleSize = GetInt(args, "minShingleSize", ShingleFilter.DEFAULT_MIN_SHINGLE_SIZE);
        if (minShingleSize < 2)
        {
            throw new ArgumentException("Invalid minShingleSize (" + minShingleSize + ") - must be at least 2");
        }

        if (minShingleSize > maxShingleSize)
        {
            throw new ArgumentException("Invalid minShingleSize (" + minShingleSize + ") - must be no greater than maxShingleSize (" + maxShingleSize + ")");
        }

        outputUnigrams = GetBoolean(args, "outputUnigrams", true);
        outputUnigramsIfNoShingles = GetBoolean(args, "outputUnigramsIfNoShingles", false);
        tokenSeparator = Get(args, "tokenSeparator", ShingleFilter.DEFAULT_TOKEN_SEPARATOR);
        fillerToken = Get(args, "fillerToken", ShingleFilter.DEFAULT_FILLER_TOKEN);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ShingleFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ShingleFilter Create(TokenStream input)
    {
        ShingleFilter r = new ShingleFilter(input, minShingleSize, maxShingleSize);
        r.SetOutputUnigrams(outputUnigrams);
        r.SetOutputUnigramsIfNoShingles(outputUnigramsIfNoShingles);
        r.SetTokenSeparator(tokenSeparator);
        r.SetFillerToken(fillerToken);
        return r;
    }
}
