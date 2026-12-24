using Lucene.Util;
using static Lucene.Analysis.Standard.StandardTokenizer;

namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="KeywordTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_keyword" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.KeywordTokenizerFactory" maxTokenLen="256"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
///
/// Options:
///
/// <list type="bullet">
/// <item><description>maxTokenLen: max token length, should be greater than 0 and less than
///       MAX_TOKEN_LENGTH_LIMIT (1024*1024). It is rare to need to change this else <see cref="KeywordTokenizer"/>::DEFAULT_BUFFER_SIZE</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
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
