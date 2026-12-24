using Lucene.Util;

namespace Lucene.Analysis.Standard;

/// <summary>
/// Factory for <see cref="StandardTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_stndrd" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory" maxTokenLength="255"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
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
