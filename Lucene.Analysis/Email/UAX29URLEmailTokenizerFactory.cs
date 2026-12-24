using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Email;

/// <summary>
/// Factory for <see cref="UAX29URLEmailTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_urlemail" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.UAX29URLEmailTokenizerFactory" maxTokenLength="255"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class UAX29URLEmailTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "uax29UrlEmail";
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new UAX29URLEmailTokenizerFactory
    /// </summary>
    public UAX29URLEmailTokenizerFactory(Dictionary<string, string> args) : base(args)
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
    public UAX29URLEmailTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override UAX29URLEmailTokenizer Create(AttributeFactory factory)
    {
        UAX29URLEmailTokenizer tokenizer = new UAX29URLEmailTokenizer(factory);
        tokenizer.SetMaxTokenLength(maxTokenLength);
        return tokenizer;
    }
}
