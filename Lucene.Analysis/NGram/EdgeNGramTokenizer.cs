using Lucene.Util;

namespace Lucene.Analysis.NGram;

public class EdgeNGramTokenizer : NGramTokenizer
{
    public static readonly int DEFAULT_MAX_GRAM_SIZE = 1;
    public static readonly int DEFAULT_MIN_GRAM_SIZE = 1;
    /// <summary>
    /// Creates EdgeNGramTokenizer that can generate n-grams in the sizes of the given range
    /// </summary>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
    public EdgeNGramTokenizer(int minGram, int maxGram) : base(minGram, maxGram, true)
    {
    }

    /// <summary>
    /// Creates EdgeNGramTokenizer that can generate n-grams in the sizes of the given range
    /// </summary>
    /// <param name = "factory">{@link org.apache.lucene.util.AttributeFactory} to use</param>
    /// <param name = "minGram">the smallest n-gram to generate</param>
    /// <param name = "maxGram">the largest n-gram to generate</param>
    public EdgeNGramTokenizer(AttributeFactory factory, int minGram, int maxGram) : base(factory, minGram, maxGram, true)
    {
    }
}
