using Lucene.Util;

namespace Lucene.Analysis.NGram;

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
    /// Creates the {@link TokenStream} of n-grams from the given {@link Reader} and {@link
    /// AttributeFactory}.
    /// </summary>
    public override Tokenizer Create(AttributeFactory factory)
    {
        return new NGramTokenizer(factory, minGramSize, maxGramSize);
    }
}
