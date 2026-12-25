namespace Lucene.Analysis.Sr;

/// <summary>
/// Factory for <see cref="SerbianNormalizationFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_srnorm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SerbianNormalizationFilterFactory"
///       haircut="bald"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 5.0.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class SerbianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "serbianNormalization";
    internal readonly string haircut;
    /// <summary>
    /// Creates a new SerbianNormalizationFilterFactory
    /// </summary>
    public SerbianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.haircut = Get(args, "haircut", Arrays.AsList("bald", "regular"), "bald");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SerbianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        if (this.haircut.Equals("regular"))
        {
            return new SerbianNormalizationRegularFilter(input);
        }
        else
        {
            return new SerbianNormalizationFilter(input);
        }
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
