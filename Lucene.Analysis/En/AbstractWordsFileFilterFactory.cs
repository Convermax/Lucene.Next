using Lucene.Util;

namespace Lucene.Analysis.En;

public abstract class AbstractWordsFileFilterFactory : TokenFilterFactory, ResourceLoaderAware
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
        format = Get(args, "format", (null == wordFiles ? null : FORMAT_WORDSET));
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Initialize the set of stopwords provided via ResourceLoader, or using defaults.
    /// </summary>
    public virtual void Inform(ResourceLoader loader)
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
