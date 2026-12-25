namespace Lucene.Analysis.Reverse;

/// <summary>
/// Factory for <see cref="ReverseStringFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_rvsstr" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ReverseStringFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: solr 1.4</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ReverseStringFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "reverseString";
    /// <summary>
    /// Creates a new ReverseStringFilterFactory
    /// </summary>
    public ReverseStringFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ReverseStringFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ReverseStringFilter Create(TokenStream @in)
    {
        return new ReverseStringFilter(@in);
    }
}
