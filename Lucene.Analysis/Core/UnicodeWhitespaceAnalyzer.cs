namespace Lucene.Analysis.Core;

public sealed class UnicodeWhitespaceAnalyzer : Analyzer
{
    /// <summary>
    /// Creates a new {@link UnicodeWhitespaceAnalyzer}
    /// </summary>
    public UnicodeWhitespaceAnalyzer()
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new UnicodeWhitespaceTokenizer());
    }
}
