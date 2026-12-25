namespace Lucene.Analysis.Ga;

/// <summary>
/// Factory for <see cref="IrishLowerCaseFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_ga" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.IrishLowerCaseFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class IrishLowerCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "irishLowercase";
    /// <summary>
    /// Creates a new IrishLowerCaseFilterFactory
    /// </summary>
    public IrishLowerCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public IrishLowerCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new IrishLowerCaseFilter(input);
    }

    // this will 'mostly work', except for special cases, just like most other filters
    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
