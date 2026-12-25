using Lucene.Analysis.Util;
using Lucene.Util;
using static Lucene.Analysis.Standard.StandardTokenizer;

namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="WhitespaceTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_ws" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory" rule="unicode"  maxTokenLen="256"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
///
/// Options:
///
/// <list type="bullet">
/// <item><description>rule: either "java" for <see cref="WhitespaceTokenizer"/> or "unicode" for <see cref="UnicodeWhitespaceTokenizer"/></description></item>
/// <item><description>maxTokenLen: max token length, should be greater than 0 and less than
///       MaxTokenLengthLimit (1024*1024). It is rare to need to change this else <see cref="CharTokenizer"/>::DEFAULT_MAX_TOKEN_LEN</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class WhitespaceTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "whitespace";
    public const string RuleJava = "java";
    public const string RuleUnicode = "unicode";
    private static readonly ICollection<string> RuleNames = Arrays.AsList(RuleJava, RuleUnicode);
    private readonly string rule;
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new WhitespaceTokenizerFactory
    /// </summary>
    public WhitespaceTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        rule = Get(args, "rule", RuleNames, RuleJava);
        maxTokenLen = GetInt(args, "maxTokenLen", CharTokenizer.DefaultMaxWordLen);
        if (maxTokenLen > MaxTokenLengthLimit || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MaxTokenLengthLimit + " passed: " + maxTokenLen);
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
            case RuleJava:
                return new WhitespaceTokenizer(factory, maxTokenLen);
            case RuleUnicode:
                return new UnicodeWhitespaceTokenizer(factory, maxTokenLen);
            default:
                throw new InvalidOperationException();
        }
    }
}
