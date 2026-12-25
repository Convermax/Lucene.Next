namespace Lucene.Analysis.Lv;

/// <summary>
/// Factory for <see cref="LatvianStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_lvstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.LatvianStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.2.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LatvianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "latvianStem";
    /// <summary>
    /// Creates a new LatvianStemFilterFactory
    /// </summary>
    public LatvianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LatvianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new LatvianStemFilter(input);
    }
}
