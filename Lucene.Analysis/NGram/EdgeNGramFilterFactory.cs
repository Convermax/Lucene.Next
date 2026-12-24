namespace Lucene.Analysis.NGram;

/// <summary>
/// Creates new instances of <see cref="EdgeNGramTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_edgngrm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.EdgeNGramFilterFactory" minGramSize="1" maxGramSize="2" preserveOriginal="true"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class EdgeNGramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "edgeNGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new EdgeNGramFilterFactory
    /// </summary>
    public EdgeNGramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = RequireInt(args, "minGramSize");
        maxGramSize = RequireInt(args, "maxGramSize");
        preserveOriginal = GetBoolean(args, "preserveOriginal", EdgeNGramTokenFilter.DEFAULT_PRESERVE_ORIGINAL);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public EdgeNGramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new EdgeNGramTokenFilter(input, minGramSize, maxGramSize, preserveOriginal);
    }
}
