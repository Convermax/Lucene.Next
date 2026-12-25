namespace Lucene.Analysis.Ar;

/// <summary>
/// Factory for <see cref="ArabicStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_arstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.ArabicNormalizationFilterFactory"/&gt;
///     &lt;filter class="solr.ArabicStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ArabicStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "arabicStem";
    /// <summary>
    /// Creates a new ArabicStemFilterFactory
    /// </summary>
    public ArabicStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ArabicStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ArabicStemFilter Create(TokenStream input)
    {
        return new ArabicStemFilter(input);
    }
}
