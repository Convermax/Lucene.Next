namespace Lucene.Analysis.Id;

/// <summary>
/// Factory for <see cref="IndonesianStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_idstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.IndonesianStemFilterFactory" stemDerivational="true"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class IndonesianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "indonesianStem";
    private readonly bool stemDerivational;
    /// <summary>
    /// Creates a new IndonesianStemFilterFactory
    /// </summary>
    public IndonesianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        stemDerivational = GetBoolean(args, "stemDerivational", true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public IndonesianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new IndonesianStemFilter(input, stemDerivational);
    }
}
