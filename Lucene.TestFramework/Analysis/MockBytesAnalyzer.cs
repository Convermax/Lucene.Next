using Lucene.Analysis;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockBytesAnalyzer : Analyzer
{
    public override TokenStreamComponents CreateComponents(string fieldName)
    {
        Tokenizer t = new MockTokenizer(MockUTF16TermAttributeImpl.Utf16TermAttributeFactory, MockTokenizer.Keyword, false, MockTokenizer.DefaultMaxTokenLength);
        return new TokenStreamComponents(t);
    }

    protected internal override AttributeFactory GetAttributeFactory(string fieldName)
    {
        return MockUTF16TermAttributeImpl.Utf16TermAttributeFactory;
    }
}
