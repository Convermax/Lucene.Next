namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="ASCIIFoldingFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ascii" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.ASCIIFoldingFilterFactory" preserveOriginal="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ASCIIFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "asciiFolding";
    private static readonly string PRESERVE_ORIGINAL = "preserveOriginal";
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new ASCIIFoldingFilterFactory
    /// </summary>
    public ASCIIFoldingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        preserveOriginal = GetBoolean(args, PRESERVE_ORIGINAL, false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ASCIIFoldingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ASCIIFoldingFilter(input, preserveOriginal);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        // The main use-case for using preserveOriginal is to match regardless of
        // case and to give better scores to exact matches. Since most multi-term
        // queries return constant scores anyway, for normalization we
        // emit only the folded token
        return new ASCIIFoldingFilter(input, false);
    }
}
