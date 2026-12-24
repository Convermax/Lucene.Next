namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="CapitalizationFilter"/>.
/// </para>
/// <para>
/// The factory takes parameters:
/// </para>
/// <list type="bullet">
/// <item><description>"onlyFirstWord" - should each word be capitalized or all of the words?</description></item>
/// <item><description>"keep" - a keep word list. Each word that should be kept separated by whitespace.</description></item>
/// <item><description>"keepIgnoreCase - true or false. If true, the keep list will be considered
///       case-insensitive.</description></item>
/// <item><description>"forceFirstLetter" - Force the first letter to be capitalized even if it is in the keep
///       list</description></item>
/// <item><description>"okPrefix" - do not change word capitalization if a word begins with something in this
///       list. for example if "McK" is on the okPrefix list, the word "McKinley" should not be
///       changed to "Mckinley"</description></item>
/// <item><description>"minWordLength" - how long the word needs to be to get capitalization applied. If the
///       minWordLength is 3, "and" &gt; "And" but "or" stays "or"</description></item>
/// <item><description>"maxWordCount" - if the token contains more then maxWordCount words, the capitalization is
///       assumed to be correct.</description></item>
/// </list>
/// <code>
/// &lt;fieldType name="text_cptlztn" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CapitalizationFilterFactory" onlyFirstWord="true"
///           keep="java solr lucene" keepIgnoreCase="false"
///           okPrefix="McK McD McA"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: solr 1.3</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CapitalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "capitalization";
    public static readonly string KEEP = "keep";
    public static readonly string KEEP_IGNORE_CASE = "keepIgnoreCase";
    public static readonly string OK_PREFIX = "okPrefix";
    public static readonly string MIN_WORD_LENGTH = "minWordLength";
    public static readonly string MAX_WORD_COUNT = "maxWordCount";
    public static readonly string MAX_TOKEN_LENGTH = "maxTokenLength";
    public static readonly string ONLY_FIRST_WORD = "onlyFirstWord";
    public static readonly string FORCE_FIRST_LETTER = "forceFirstLetter";
    internal CharArraySet keep;
    // for Example: McK
    internal ICollection<char[]> okPrefix = Collections.EmptyList<char[]>();
    // don't modify capitalization for words shorter then this
    internal readonly int minWordLength;
    internal readonly int maxWordCount;
    internal readonly int maxTokenLength;
    internal readonly bool onlyFirstWord;
    // make sure the first letter is capital even if it is in the keep list
    internal readonly bool forceFirstLetter;
    /// <summary>
    /// Creates a new CapitalizationFilterFactory
    /// </summary>
    public CapitalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        bool ignoreCase = GetBoolean(args, KEEP_IGNORE_CASE, false);
        HashSet<string> k = GetSet(args, KEEP);
        if (k != null)
        {
            keep = new CharArraySet(10, ignoreCase);
            keep.AddAll(k);
        }

        k = GetSet(args, OK_PREFIX);
        if (k != null)
        {
            okPrefix = new List<char[]>();
            foreach (string item in k)
            {
                okPrefix.Add(item.ToCharArray());
            }
        }

        minWordLength = GetInt(args, MIN_WORD_LENGTH, 0);
        maxWordCount = GetInt(args, MAX_WORD_COUNT, CapitalizationFilter.DEFAULT_MAX_WORD_COUNT);
        maxTokenLength = GetInt(args, MAX_TOKEN_LENGTH, CapitalizationFilter.DEFAULT_MAX_TOKEN_LENGTH);
        onlyFirstWord = GetBoolean(args, ONLY_FIRST_WORD, true);
        forceFirstLetter = GetBoolean(args, FORCE_FIRST_LETTER, true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CapitalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override CapitalizationFilter Create(TokenStream input)
    {
        return new CapitalizationFilter(input, onlyFirstWord, keep, forceFirstLetter, okPrefix, minWordLength, maxWordCount, maxTokenLength);
    }
}
