namespace Lucene.Analysis.NGram;

/// <summary>
/// Factory for <see cref="NGramTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ngrm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.NGramFilterFactory" minGramSize="1" maxGramSize="2" preserveOriginal="true"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class NGramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "nGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new NGramFilterFactory
    /// </summary>
    public NGramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = RequireInt(args, "minGramSize");
        maxGramSize = RequireInt(args, "maxGramSize");
        preserveOriginal = GetBoolean(args, "preserveOriginal", NGramTokenFilter.DEFAULT_PRESERVE_ORIGINAL);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NGramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new NGramTokenFilter(input, minGramSize, maxGramSize, preserveOriginal);
    }
}
