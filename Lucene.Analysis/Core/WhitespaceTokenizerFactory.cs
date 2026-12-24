using J2N;
using Lucene.Analysis.Util;
using Lucene.Util;
using static Lucene.Analysis.Standard.StandardTokenizer;

namespace Lucene.Analysis.Core;

public class WhitespaceTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "whitespace";
    public const string RULE_JAVA = "java";
    public const string RULE_UNICODE = "unicode";
    private static readonly ICollection<string> RULE_NAMES = DummyArrays.AsList(RULE_JAVA, RULE_UNICODE);
    private readonly string rule;
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new WhitespaceTokenizerFactory
    /// </summary>
    public WhitespaceTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        rule = Get(args, "rule", RULE_NAMES, RULE_JAVA);
        maxTokenLen = GetInt(args, "maxTokenLen", CharTokenizer.DEFAULT_MAX_WORD_LEN);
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
    public WhitespaceTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        switch (rule)
        {
            case RULE_JAVA:
                return new WhitespaceTokenizer(factory, maxTokenLen);
            case RULE_UNICODE:
                return new UnicodeWhitespaceTokenizer(factory, maxTokenLen);
            default:
                throw new InvalidOperationException();
                break;
        }
    }
}
