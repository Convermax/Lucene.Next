namespace Lucene.Analysis.Fa;

/// <summary>
/// Factory for <see cref="PersianNormalizationFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_fanormal" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;charFilter class="solr.PersianCharFilterFactory"/&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.PersianNormalizationFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class PersianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "persianNormalization";
    /// <summary>
    /// Creates a new PersianNormalizationFilterFactory
    /// </summary>
    public PersianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PersianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new PersianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
