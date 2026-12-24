namespace Lucene.Analysis.El;

/// <summary>
/// Factory for <see cref="GreekLowerCaseFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_glc" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.GreekLowerCaseFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class GreekLowerCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "greekLowercase";
    /// <summary>
    /// Creates a new GreekLowerCaseFilterFactory
    /// </summary>
    public GreekLowerCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GreekLowerCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream @in)
    {
        return new GreekLowerCaseFilter(@in);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
