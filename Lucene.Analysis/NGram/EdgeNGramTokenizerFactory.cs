using Lucene.Util;

namespace Lucene.Analysis.NGram;

/// <summary>
/// Creates new instances of <see cref="EdgeNGramTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_edgngrm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.EdgeNGramTokenizerFactory" minGramSize="1" maxGramSize="1"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class EdgeNGramTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "edgeNGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    /// <summary>
    /// Creates a new EdgeNGramTokenizerFactory
    /// </summary>
    public EdgeNGramTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = GetInt(args, "minGramSize", EdgeNGramTokenizer.DEFAULT_MIN_GRAM_SIZE);
        maxGramSize = GetInt(args, "maxGramSize", EdgeNGramTokenizer.DEFAULT_MAX_GRAM_SIZE);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public EdgeNGramTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    public override Tokenizer Create(AttributeFactory factory)
    {
        return new EdgeNGramTokenizer(factory, minGramSize, maxGramSize);
    }
}
