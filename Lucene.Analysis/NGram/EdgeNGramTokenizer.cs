using Lucene.Util;

namespace Lucene.Analysis.NGram;

/// <summary>
/// <para>
/// Tokenizes the input from an edge into n-grams of given size(s).
/// </para>
/// <para>
/// This <see cref="Lucene.Analysis.Tokenizer"/> create n-grams from the beginning edge of a input token.
/// </para>
/// <para>
/// As of Lucene 4.4, this class supports pre-tokenization and correctly handles supplementary characters.
/// </para>
/// </summary>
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
    /// <param name="factory"><c>Lucene.Util.AttributeFactory</c> to use</param>
    /// <param name="minGram">the smallest n-gram to generate</param>
    /// <param name="maxGram">the largest n-gram to generate</param>
    public EdgeNGramTokenizer(AttributeFactory factory, int minGram, int maxGram) : base(factory, minGram, maxGram, true)
    {
    }
}
