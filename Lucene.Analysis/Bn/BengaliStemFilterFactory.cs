namespace Lucene.Analysis.Bn;

/// <summary>
/// Factory for <see cref="BengaliStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_histem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.BengaliStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 7.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class BengaliStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "bengaliStem";
    public BengaliStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public BengaliStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new BengaliStemFilter(input);
    }
}
