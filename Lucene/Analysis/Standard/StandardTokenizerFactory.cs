using Lucene.Util;

namespace Lucene.Analysis.Standard;

public class StandardTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "standard";
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new StandardTokenizerFactory
    /// </summary>
    public StandardTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenLength = GetInt(args, "maxTokenLength", StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StandardTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override StandardTokenizer Create(AttributeFactory factory)
    {
        StandardTokenizer tokenizer = new StandardTokenizer(factory);
        tokenizer.SetMaxTokenLength(maxTokenLength);
        return tokenizer;
    }
}
