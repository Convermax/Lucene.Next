using J2N;
using Lucene.Util;
using static Lucene.Analysis.Standard.StandardTokenizer;

namespace Lucene.Analysis.Core;

public class KeywordTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keyword";
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new KeywordTokenizerFactory
    /// </summary>
    public KeywordTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenLen = GetInt(args, "maxTokenLen", KeywordTokenizer.DEFAULT_BUFFER_SIZE);
        if (maxTokenLen > MAX_TOKEN_LENGTH_LIMIT || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + maxTokenLen);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args.MapToString());
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override KeywordTokenizer Create(AttributeFactory factory)
    {
        return new KeywordTokenizer(factory, maxTokenLen);
    }
}
