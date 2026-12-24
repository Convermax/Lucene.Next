namespace Lucene.Analysis.Gl;

/// <summary>
/// Factory for <see cref="GalicianMinimalStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_glplural" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.GalicianMinimalStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class GalicianMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "galicianMinimalStem";
    /// <summary>
    /// Creates a new GalicianMinimalStemFilterFactory
    /// </summary>
    public GalicianMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GalicianMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new GalicianMinimalStemFilter(input);
    }
}
