using Lucene.Util;

namespace Lucene.Analysis.En;

/// <summary>
/// <para>
/// Abstract parent class for analysis factories that accept a stopwords file as input.
/// </para>
/// <para>
/// Concrete implementations can leverage the following input attributes. All attributes are
/// optional:
/// </para>
/// <list type="bullet">
/// <item><description><c>ignoreCase</c> defaults to <c>false</c></description></item>
/// <item><description><c>words</c> should be the name of a stopwords file to parse, if not specified the
///       factory will use the value provided by <c>CreateDefaultWords()</c> implementation in
///       concrete subclass.</description></item>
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
public abstract class AbstractWordsFileFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    public static readonly string FORMAT_WORDSET = "wordset";
    public static readonly string FORMAT_SNOWBALL = "snowball";
    private CharArraySet words;
    private readonly string wordFiles;
    private readonly string format;
    private readonly bool ignoreCase;
    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    protected AbstractWordsFileFilterFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Initialize this factory via a set of key-value pairs.
    /// </summary>
    public AbstractWordsFileFilterFactory(Dictionary<string, string> args) : base(args)
    {
        wordFiles = Get(args, "words");
        format = Get(args, "format", null == wordFiles ? null : FORMAT_WORDSET);
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Initialize the set of stopwords provided via ResourceLoader, or using defaults.
    /// </summary>
    public virtual void Inform(IResourceLoader loader)
    {
        if (wordFiles != null)
        {
            if (FORMAT_WORDSET.EqualsIgnoreCase(format))
            {
                words = GetWordSet(loader, wordFiles, ignoreCase);
            }
            else if (FORMAT_SNOWBALL.EqualsIgnoreCase(format))
            {
                words = GetSnowballWordSet(loader, wordFiles, ignoreCase);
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

            words = CreateDefaultWords();
        }
    }

    /// <summary>
    /// Default word set implementation.
    /// </summary>
    protected abstract CharArraySet CreateDefaultWords();
    public virtual CharArraySet GetWords()
    {
        return words;
    }

    public virtual string GetWordFiles()
    {
        return wordFiles;
    }

    public virtual string GetFormat()
    {
        return format;
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }
}
