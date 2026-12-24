using Lucene.Util;

namespace Lucene.Analysis.NGram;

/// <summary>
/// Factory for <see cref="NGramTokenizer"/>.
///
/// <code>
/// &lt;fieldType name="text_ngrm" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.NGramTokenizerFactory" minGramSize="1" maxGramSize="2"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class NGramTokenizerFactory : TokenizerFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "nGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    /// <summary>
    /// Creates a new NGramTokenizerFactory
    /// </summary>
    public NGramTokenizerFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = GetInt(args, "minGramSize", NGramTokenizer.DEFAULT_MIN_NGRAM_SIZE);
        maxGramSize = GetInt(args, "maxGramSize", NGramTokenizer.DEFAULT_MAX_NGRAM_SIZE);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NGramTokenizerFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Creates the <see cref="Lucene.Analysis.TokenStream"/> of n-grams from the given <see cref="TextReader"/> and <see cref="AttributeFactory"/>.
    /// </summary>
    public override Tokenizer Create(AttributeFactory factory)
    {
        return new NGramTokenizer(factory, minGramSize, maxGramSize);
    }
}
