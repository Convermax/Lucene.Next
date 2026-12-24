using Lucene.Util;

namespace Lucene.Analysis.Th;

public class ThaiTokenizerFactory : TokenizerFactory, ResourceLoaderAware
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

    public virtual void Inform(ResourceLoader loader)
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
