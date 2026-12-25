namespace Lucene.Analysis.Classic;

/// <summary>
/// Factory for <see cref="ClassicFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_clssc" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.ClassicTokenizerFactory"/&gt;
///     &lt;filter class="solr.ClassicFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ClassicFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "classic";
    /// <summary>
    /// Creates a new ClassicFilterFactory
    /// </summary>
    public ClassicFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ClassicFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new ClassicFilter(input);
    }
}
