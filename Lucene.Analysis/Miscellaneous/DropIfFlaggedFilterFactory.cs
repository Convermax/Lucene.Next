namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Provides a filter that will drop tokens matching a set of flags. This might be used if you had
/// both custom filters that identify tokens to be removed, but need to run before other filters that
/// want to see the token that will eventually be dropped. Alternately you might have separate flag
/// setting filters and then remove tokens that match a particular combination of those filters.<br/>
/// <br/>
/// In Solr this might be configured such as
///
/// <code>
///     &lt;analyzer type="index"&gt;
///       &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///       &lt;-- other filters --&gt;
///       &lt;filter class="solr.DropIfFlaggedFilterFactory" dropFlags="9"/&gt;
///     &lt;/analyzer&gt;
/// </code>
///
/// The above would drop any token that had the first and fourth bit set.
/// </summary>
/// <remarks>
/// <para>Since: 8.8.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public sealed class DropIfFlaggedFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dropIfFlagged";
    private readonly int dropFlags;
    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    public DropIfFlaggedFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dropFlags = GetInt(args, "dropFlags", 2);
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DropIfFlaggedFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DropIfFlaggedFilter(input, dropFlags);
    }
}
