using Lucene.Analysis.Util;
using Lucene.Util;
using static Lucene.Analysis.Standard.StandardTokenizer;

namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="LetterTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_letter" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.LetterTokenizerFactory" maxTokenLen="256"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
///
/// Options:
///
/// <list type="bullet">
/// <item><description>maxTokenLen: max token length, must be greater than 0 and less than MAX_TOKEN_LENGTH_LIMIT
///       (1024*1024). It is rare to need to change this else <see cref="CharTokenizer"/>::DEFAULT_MAX_TOKEN_LEN</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class LetterTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "letter";
    private readonly int maxTokenLen;
    /// <summary>
    /// Creates a new LetterTokenizerFactory
    /// </summary>
    public LetterTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        maxTokenLen = GetInt(args, "maxTokenLen", CharTokenizer.DEFAULT_MAX_WORD_LEN);
        if (maxTokenLen > MAX_TOKEN_LENGTH_LIMIT || maxTokenLen <= 0)
        {
            throw new ArgumentException("maxTokenLen must be greater than 0 and less than " + MAX_TOKEN_LENGTH_LIMIT + " passed: " + maxTokenLen);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public LetterTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override LetterTokenizer Create(AttributeFactory factory)
    {
        return new LetterTokenizer(factory, maxTokenLen);
    }
}
