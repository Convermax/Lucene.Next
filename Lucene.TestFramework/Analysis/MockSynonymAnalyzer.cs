using Lucene.Analysis;

namespace Lucene.Tests.Analysis;

public class MockSynonymAnalyzer : Analyzer
{
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        MockTokenizer tokenizer = new MockTokenizer();
        return new TokenStreamComponents(tokenizer, new MockSynonymFilter(tokenizer));
    }
}
