namespace Lucene.Analysis.De;

/// <summary>
/// Factory for <see cref="GermanStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_destem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.GermanStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class GermanStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "germanStem";
    /// <summary>
    /// Creates a new GermanStemFilterFactory
    /// </summary>
    public GermanStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GermanStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override GermanStemFilter Create(TokenStream @in)
    {
        return new GermanStemFilter(@in);
    }
}
