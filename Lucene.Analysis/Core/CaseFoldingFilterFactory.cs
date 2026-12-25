namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="Lucene.Analysis.CaseFoldingFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_fold" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CaseFoldingFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 10.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CaseFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "caseFolding";

    /// <summary>
    /// Creates a new CaseFoldingFilterFactory
    /// </summary>
    public CaseFoldingFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CaseFoldingFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CaseFoldingFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
