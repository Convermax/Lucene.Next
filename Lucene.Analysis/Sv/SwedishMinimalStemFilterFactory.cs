namespace Lucene.Analysis.Sv;

/// <summary>
/// Factory for <see cref="SwedishMinimalStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_svminstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SwedishMinimalStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 9.0.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class SwedishMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "swedishMinimalStem";
    /// <summary>
    /// Creates a new SwedishMinimalStemFilterFactory
    /// </summary>
    public SwedishMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SwedishMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SwedishMinimalStemFilter(input);
    }
}
