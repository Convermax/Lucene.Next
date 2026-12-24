namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <c>Lucene.Analysis.Miscellaneous.TruncateTokenFilter</c>.
/// </para>
/// <para>
/// Fixed prefix truncation, as a stemming method, produces good results on Turkish language. It
/// is reported that F5, using first 5 characters, produced best results in <see href="https://doi.org/10.1002/asi.20750">Information Retrieval on Turkish Texts</see>
/// </para>
/// <para>
/// Since Lucene 10.5, the filter correctly handles codepoints and truncates after <c>truncateAfterCodePoints</c> codepoints, no longer producing incomplete surrogate pairs. If no
/// parameter is given, it uses a prefix length of 5. In case you change to the more modern codepoint
/// behaviour, reindexing may be required if your documents contain surrogate pairs (like emojis).
/// </para>
/// <para>
/// The following type is recommended for "<i>diacritics-insensitive search</i>" for Turkish:
/// </para>
/// <code>
/// &lt;fieldType name="text_tr_ascii_f5" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.ApostropheFilterFactory"/&gt;
///     &lt;filter class="solr.TurkishLowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.ASCIIFoldingFilterFactory" preserveOriginal="true"/&gt;
///     &lt;filter class="solr.KeywordRepeatFilterFactory"/&gt;
///     &lt;filter class="solr.TruncateTokenFilterFactory" truncateAfterCodePoints="5"/&gt;
///     &lt;filter class="solr.RemoveDuplicatesTokenFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.8.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TruncateTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "truncate";
    public static readonly string TRUNCATE_AFTER_CODEPOINTS_KEY = "truncateAfterCodePoints";
    public static readonly string TRUNCATE_AFTER_CHARS_KEY = "truncateAfterChars";
    private readonly int truncateAfter;
    private readonly Func<TokenStream, int, TruncateTokenFilter> factory;
    public TruncateTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        Dictionary<string, Func<TokenStream, int, TruncateTokenFilter>> paramMapping = new Dictionary<string, Func<TokenStream, int, TruncateTokenFilter>>
        {
            { TRUNCATE_AFTER_CODEPOINTS_KEY, TruncateTokenFilter.TruncateAfterCodePoints },
            { TRUNCATE_AFTER_CHARS_KEY, TruncateTokenFilter.TruncateAfterChars }
        };
        var avail = paramMapping.Keys.Where(args.ContainsKey).ToList();
        if (avail.Count() > 1)
        {
            throw new ArgumentException("Can only give one of the following parameters: [" + string.Join(", ", paramMapping.Keys) + "]");
        }

        string truncationMode = luceneMatchVersion.OnOrAfter(Version.LUCENE_10_5_0)
            ? TRUNCATE_AFTER_CODEPOINTS_KEY
            : TRUNCATE_AFTER_CHARS_KEY;
        string param = avail.FirstOrDefault() ?? truncationMode;
        this.truncateAfter = GetInt(args, param, 5);
        this.factory = paramMapping[param];
        if (truncateAfter < 1)
        {
            throw new ArgumentException(param + " parameter must be a positive number: " + truncateAfter);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameter(s): " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TruncateTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return factory(input, truncateAfter);
    }
}
