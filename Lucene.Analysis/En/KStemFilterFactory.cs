namespace Lucene.Analysis.En;

/// <summary>
/// Factory for <see cref="KStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_kstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.KStemFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.3.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class KStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "kStem";
    /// <summary>
    /// Creates a new KStemFilterFactory
    /// </summary>
    public KStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new KStemFilter(input);
    }
}
