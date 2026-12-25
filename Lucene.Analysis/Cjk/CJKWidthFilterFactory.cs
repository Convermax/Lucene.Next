namespace Lucene.Analysis.Cjk;

/// <summary>
/// Factory for <see cref="CJKWidthFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_cjk" class="solr.TextField"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.CJKWidthFilterFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.CJKBigramFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CJKWidthFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "cjkWidth";
    /// <summary>
    /// Creates a new CJKWidthFilterFactory
    /// </summary>
    public CJKWidthFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKWidthFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CJKWidthFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
