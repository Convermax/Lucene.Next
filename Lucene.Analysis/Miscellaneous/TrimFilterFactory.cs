namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="TrimFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_trm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.NGramTokenizerFactory"/&gt;
///     &lt;filter class="solr.TrimFilterFactory" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="TrimFilter"/>
public class TrimFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "trim";
    /// <summary>
    /// Creates a new TrimFilterFactory
    /// </summary>
    public TrimFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TrimFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TrimFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
