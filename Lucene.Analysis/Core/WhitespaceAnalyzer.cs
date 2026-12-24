namespace Lucene.Analysis.Core;

public sealed class WhitespaceAnalyzer : Analyzer
{
    private readonly int maxTokenLength;
    /// <summary>
    /// Creates a new {@link WhitespaceAnalyzer} with a maximum token length of 255 chars
    /// </summary>
    public WhitespaceAnalyzer() : this(WhitespaceTokenizer.DEFAULT_MAX_WORD_LEN)
    {
    }

    /// <summary>
    /// Creates a new {@link WhitespaceAnalyzer} with a custom maximum token length
    /// </summary>
    /// <param name = "maxTokenLength">the maximum token length the analyzer will emit</param>
    public WhitespaceAnalyzer(int maxTokenLength)
    {
        this.maxTokenLength = maxTokenLength;
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new WhitespaceTokenizer(maxTokenLength));
    }
}
