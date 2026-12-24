namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="LowerCaseFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_lwrcase" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LowerCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "lowercase";
    /// <summary>
    /// Creates a new LowerCaseFilterFactory
    /// </summary>
    public LowerCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LowerCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new LowerCaseFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
