namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="HyphenatedWordsFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_hyphn" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.HyphenatedWordsFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class HyphenatedWordsFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hyphenatedWords";
    /// <summary>
    /// Creates a new HyphenatedWordsFilterFactory
    /// </summary>
    public HyphenatedWordsFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HyphenatedWordsFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override HyphenatedWordsFilter Create(TokenStream input)
    {
        return new HyphenatedWordsFilter(input);
    }
}
