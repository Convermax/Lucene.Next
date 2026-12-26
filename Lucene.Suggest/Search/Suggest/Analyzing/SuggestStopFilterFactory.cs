using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Util;

namespace Lucene.Search.Suggest.Analyzing;

/// <summary>
/// <para>
/// Factory for <see cref="SuggestStopFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="autosuggest" class="solr.TextField"
///            positionIncrementGap="100" autoGeneratePhraseQueries="true"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SuggestStopFilterFactory" ignoreCase="true"
///             words="stopwords.txt" format="wordset"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// All attributes are optional:
/// </para>
/// <list type="bullet">
/// <item><description><c>ignoreCase</c> defaults to <c>false</c></description></item>
/// <item><description><c>words</c> should be the name of a stopwords file to parse, if not specified the
///       factory will use <see cref="EnglishAnalyzer.EnglishStopWordsSet"/></description></item>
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
///       character. Blank lines are ignored. See <see cref="WordlistLoader.GetLines">WordlistLoader.getLines</see> for details.</description></item>
/// <item><description><c>snowball</c> - This format allows for multiple words specified on each line, and
///       trailing comments may be specified using the vertical line ("&#124;"). Blank lines are
///       ignored. See <see cref="WordlistLoader.GetSnowballWordSet(System.IO.TextReader)">WordlistLoader.getSnowballWordSet</see>
///       for details.</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 5.0.0</para>
/// <para>@lucene.spi <see cref="Name"/></para>
/// </remarks>
public class SuggestStopFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "suggestStop";

    /// <summary>
    /// the default format, one word per line, whole line comments start with "#"
    /// </summary>
    public static readonly string FormatWordset = "wordset";

    /// <summary>
    /// multiple words may be specified on each line, trailing comments start with "&#124;"
    /// </summary>
    public static readonly string FormatSnowball = "snowball";

    private CharArraySet stopWords;
    private readonly string stopWordFiles;
    private readonly string format;
    private readonly bool ignoreCase;

    /// <summary>
    /// Creates a new StopFilterFactory
    /// </summary>
    public SuggestStopFilterFactory(Dictionary<string, string> args) : base(args)
    {
        stopWordFiles = Get(args, "words");
        format = Get(args, "format", (null == stopWordFiles ? null : FormatWordset));
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SuggestStopFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (stopWordFiles != null)
        {
            if (FormatWordset.EqualsIgnoreCase(format))
            {
                stopWords = GetWordSet(loader, stopWordFiles, ignoreCase);
            }
            else if (FormatSnowball.EqualsIgnoreCase(format))
            {
                stopWords = GetSnowballWordSet(loader, stopWordFiles, ignoreCase);
            }
            else
            {
                throw new ArgumentException("Unknown 'format' specified for 'words' file: " + format);
            }
        }
        else
        {
            if (null != format)
            {
                throw new ArgumentException("'format' can not be specified w/o an explicit 'words' file: " + format);
            }

            stopWords = new CharArraySet(EnglishAnalyzer.EnglishStopWordsSet, ignoreCase);
        }
    }

    /// <summary>
    /// Whether or not to ignore case
    /// </summary>
    public virtual bool IsIgnoreCase => ignoreCase;

    /// <summary>
    /// Returns the configured stopword set
    /// </summary>
    public virtual CharArraySet StopWords => stopWords;

    public override TokenStream Create(TokenStream input)
    {
        SuggestStopFilter suggestStopFilter = new SuggestStopFilter(input, stopWords);
        return suggestStopFilter;
    }
}
