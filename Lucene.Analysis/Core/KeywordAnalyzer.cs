namespace Lucene.Analysis.Core;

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
