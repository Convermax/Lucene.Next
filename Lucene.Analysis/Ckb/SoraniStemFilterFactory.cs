namespace Lucene.Analysis.Ckb;

/// <summary>
/// Factory for <see cref="SoraniStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ckbstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.SoraniNormalizationFilterFactory"/&gt;
///     &lt;filter class="solr.SoraniStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.7.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class SoraniStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "soraniStem";
    /// <summary>
    /// Creates a new SoraniStemFilterFactory
    /// </summary>
    public SoraniStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SoraniStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override SoraniStemFilter Create(TokenStream input)
    {
        return new SoraniStemFilter(input);
    }
}
