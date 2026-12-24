using Lucene.Analysis;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockBytesAnalyzer : Analyzer
{
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer t = new MockTokenizer(MockUTF16TermAttributeImpl.UTF16_TERM_ATTRIBUTE_FACTORY, MockTokenizer.KEYWORD, false, MockTokenizer.DEFAULT_MAX_TOKEN_LENGTH);
        return new TokenStreamComponents(t);
    }

    protected internal override AttributeFactory AttributeFactory(string fieldName)
    {
        return MockUTF16TermAttributeImpl.UTF16_TERM_ATTRIBUTE_FACTORY;
    }
}
