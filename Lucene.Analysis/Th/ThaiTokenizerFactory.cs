using Lucene.Util;

namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_thai" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.ThaiTokenizerFactory" dictionary="custom_words.txt"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 4.10.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ThaiTokenizerFactory : TokenizerFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thai";
    private readonly string dictFile;
    private readonly int bufferSize;
    private CharArraySet dictionary;
    /// <summary>
    /// Creates a new ThaiTokenizerFactory
    /// </summary>
    public ThaiTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Get(args, "dictionary");
        bufferSize = GetInt(args, "bufferSize", ThaiTokenizer.DEFAULT_BUFFER_SIZE);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ThaiTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (dictFile != null)
        {
            dictionary = GetWordSet(loader, dictFile, false);
        }
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        return new ThaiTokenizer(factory, dictionary, bufferSize);
    }
}
