using Lucene.Util;

namespace Lucene.Analysis.Wikipedia;

public class WikipediaTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "wikipedia";
    public static readonly string TOKEN_OUTPUT = "tokenOutput";
    public static readonly string UNTOKENIZED_TYPES = "untokenizedTypes";
    protected readonly int tokenOutput;
    protected ISet<string> untokenizedTypes;
    /// <summary>
    /// Creates a new WikipediaTokenizerFactory
    /// </summary>
    public WikipediaTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        tokenOutput = GetInt(args, TOKEN_OUTPUT, WikipediaTokenizer.TOKENS_ONLY);
        untokenizedTypes = GetSet(args, UNTOKENIZED_TYPES);
        if (untokenizedTypes == null)
        {
            untokenizedTypes = Collections.EmptySet<string>();
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public WikipediaTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override WikipediaTokenizer Create(AttributeFactory factory)
    {
        return new WikipediaTokenizer(factory, tokenOutput, untokenizedTypes);
    }
}
