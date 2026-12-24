namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="ScandinavianFoldingFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_scandfold" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ScandinavianFoldingFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ScandinavianFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "scandinavianFolding";
    public ScandinavianFoldingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ScandinavianFoldingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ScandinavianFoldingFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
