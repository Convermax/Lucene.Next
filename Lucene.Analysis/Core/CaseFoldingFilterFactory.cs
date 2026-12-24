using J2N;

namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for {@link CaseFoldingFilter}.
///
/// <pre><code class="language-xml">
/// &lt;fieldType name="text_fold" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CaseFoldingFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;</code></pre>
/// </summary>
/// <remarks>@since 10.6.0</remarks>
/// <remarks>@lucene.spi {@value #NAME}</remarks>
public class CaseFoldingFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "caseFolding";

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
