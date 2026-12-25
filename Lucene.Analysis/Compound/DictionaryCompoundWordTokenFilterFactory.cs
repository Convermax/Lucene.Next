using Lucene.Util;

namespace Lucene.Analysis.Compound;

/// <summary>
/// Factory for <see cref="DictionaryCompoundWordTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_dictcomp" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DictionaryCompoundWordTokenFilterFactory" dictionary="dictionary.txt"
///         minWordSize="5" minSubwordSize="2" maxSubwordSize="15" onlyLongestMatch="true"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class DictionaryCompoundWordTokenFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    private static readonly Logger LOG = Logger.GetLogger(typeof(DictionaryCompoundWordTokenFilterFactory).GetName());
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dictionaryCompoundWord";
    private CharArraySet dictionary;
    private readonly string dictFile;
    private readonly int minWordSize;
    private readonly int minSubwordSize;
    private readonly int maxSubwordSize;
    private readonly bool onlyLongestMatchIgnoreSubwords;
    /// <summary>
    /// Creates a new DictionaryCompoundWordTokenFilterFactory
    /// </summary>
    public DictionaryCompoundWordTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Require(args, "dictionary");
        minWordSize = GetInt(args, "minWordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE);
        minSubwordSize = GetInt(args, "minSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE);
        maxSubwordSize = GetInt(args, "maxSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE);
        bool onlyLongestMatch = GetBoolean(args, "onlyLongestMatch", true);
        if (onlyLongestMatch)
            LOG.Warning("onlyLongestMatch has been removed and replaced by onlyLongestMatchIgnoreSubwords");
        onlyLongestMatchIgnoreSubwords = GetBoolean(args, "onlyLongestMatchIgnoreSubwords", true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DictionaryCompoundWordTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        dictionary = base.GetWordSet(loader, dictFile, false);
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the dictionary is null, it means it was empty
        if (dictionary == null)
        {
            return input;
        }

        return new DictionaryCompoundWordTokenFilter(input, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatchIgnoreSubwords);
    }
}
