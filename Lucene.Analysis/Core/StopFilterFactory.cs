using Lucene.Analysis.En;

namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Factory for <see cref="StopFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_stop" class="solr.TextField" positionIncrementGap="100" autoGeneratePhraseQueries="true"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.StopFilterFactory" ignoreCase="true"
///             words="stopwords.txt" format="wordset"
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// All attributes are optional:
/// </para>
/// <list type="bullet">
/// <item><description><c>ignoreCase</c> defaults to <c>false</c></description></item>
/// <item><description><c>words</c> should be the name of a stopwords file to parse, if not specified the
///       factory will use <c>EnglishAnalyzer.ENGLISH_STOP_WORDS_SET</c></description></item>
/// <item><description><c>format</c> defines how the <c>words</c> file will be parsed, and defaults to
///       <c>wordset</c>. If <c>words</c> is not specified, then <c>format</c> must
///       not be specified.</description></item>
/// </list>
/// <para>
/// The valid values for the <c>format</c> option are:
/// </para>
/// <list type="bullet">
/// <item><description><c>wordset</c> - This is the default format, which supports one word per line
///       (including any intra-word whitespace) and allows whole line comments beginning with the "#"
///       character. Blank lines are ignored. See <see cref="Lucene.Analysis.WordlistLoader.GetLines">WordlistLoader.getLines</see> for details.</description></item>
/// <item><description><c>snowball</c> - This format allows for multiple words specified on each line, and
///       trailing comments may be specified using the vertical line ("&#124;"). Blank lines are
///       ignored. See <see cref="Lucene.Analysis.WordlistLoader.GetSnowballWordSet(Stream)">WordlistLoader.getSnowballWordSet</see>
///       for details.</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class StopFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "stop";
    /// <summary>
    /// Creates a new StopFilterFactory
    /// </summary>
    public StopFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StopFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual CharArraySet GetStopWords()
    {
        return GetWords();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return new CharArraySet(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, IsIgnoreCase());
    }

    public override TokenStream Create(TokenStream input)
    {
        StopFilter stopFilter = new StopFilter(input, GetWords());
        return stopFilter;
    }
}
