using Lucene.Analysis.Standard;
using Lucene.Util;

namespace Lucene.Analysis.Classic;

/// <summary>
/// Factory for <see cref="ClassicTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_clssc" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.ClassicTokenizerFactory" maxTokenLength="120"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class ClassicTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "classic";
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new ClassicTokenizerFactory
    /// </summary>
    public ClassicTokenizerFactory(Dictionary<string, string> args) : base(args)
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
    public ClassicTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override ClassicTokenizer Create(AttributeFactory factory)
    {
        ClassicTokenizer tokenizer = new ClassicTokenizer(factory);
        tokenizer.SetMaxTokenLength(maxTokenLength);
        return tokenizer;
    }
}
