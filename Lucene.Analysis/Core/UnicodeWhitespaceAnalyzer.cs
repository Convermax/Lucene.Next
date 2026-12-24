namespace Lucene.Analysis.Core;

/// <summary>
/// An Analyzer that uses <see cref="UnicodeWhitespaceTokenizer"/>.
/// </summary>
/// <remarks>Since: 5.4.0</remarks>
public sealed class UnicodeWhitespaceAnalyzer : Analyzer
{
    /// <summary>
    /// Creates a new <see cref="UnicodeWhitespaceAnalyzer"/>
    /// </summary>
    public UnicodeWhitespaceAnalyzer()
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new UnicodeWhitespaceTokenizer());
    }
}
