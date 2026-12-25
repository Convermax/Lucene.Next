namespace Lucene.Analysis.Tr;

/// <summary>
/// Factory for <see cref="ApostropheFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_tr_lower_apostrophes" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.ApostropheFilterFactory"/&gt;
///     &lt;filter class="solr.TurkishLowerCaseFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.8.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ApostropheFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "apostrophe";
    public ApostropheFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameter(s): " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ApostropheFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ApostropheFilter(input);
    }
}
