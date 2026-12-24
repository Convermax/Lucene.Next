namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="RemoveDuplicatesTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_rmdup" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.RemoveDuplicatesTokenFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class RemoveDuplicatesTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "removeDuplicates";
    /// <summary>
    /// Creates a new RemoveDuplicatesTokenFilterFactory
    /// </summary>
    public RemoveDuplicatesTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public RemoveDuplicatesTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override RemoveDuplicatesTokenFilter Create(TokenStream input)
    {
        return new RemoveDuplicatesTokenFilter(input);
    }
}
