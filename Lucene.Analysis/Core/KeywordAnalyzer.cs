namespace Lucene.Analysis.Core;

/// <summary>
/// "Tokenizes" the entire stream as a single token. This is useful for data like zip codes, ids, and
/// some product names.
/// </summary>
/// <remarks>Since: 3.1</remarks>
public sealed class KeywordAnalyzer : Analyzer
{
    public KeywordAnalyzer()
    {
    }

    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        return new TokenStreamComponents(new KeywordTokenizer());
    }
}
