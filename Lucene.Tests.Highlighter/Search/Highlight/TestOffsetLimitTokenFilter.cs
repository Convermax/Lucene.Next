using Lucene.Analysis;
using Lucene.Tests.Analysis;

namespace Lucene.Search.Highlight;

public class TestOffsetLimitTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestFilter()
    {
        // we disable MockTokenizer checks because we will forcefully limit the
        // tokenstream and call end() before incrementToken() returns false.
        MockTokenizer stream = new MockTokenizer(MockTokenizer.Whitespace, false);
        stream.SetReader(new StringReader("short toolong evenmuchlongertext a ab toolong foo"));
        stream.SetEnableChecks(false);
        OffsetLimitTokenFilter filter = new OffsetLimitTokenFilter(stream, 10);
        AssertTokenStreamContents(filter, new string[] { "short", "toolong" });

        stream = new MockTokenizer(MockTokenizer.Whitespace, false);
        stream.SetReader(new StringReader("short toolong evenmuchlongertext a ab toolong foo"));
        stream.SetEnableChecks(false);
        filter = new OffsetLimitTokenFilter(stream, 12);
        AssertTokenStreamContents(filter, new string[] { "short", "toolong" });

        stream = new MockTokenizer(MockTokenizer.Whitespace, false);
        stream.SetReader(new StringReader("short toolong evenmuchlongertext a ab toolong foo"));
        stream.SetEnableChecks(false);
        filter = new OffsetLimitTokenFilter(stream, 30);
        AssertTokenStreamContents(filter, new string[] { "short", "toolong", "evenmuchlongertext" });

        CheckOneTerm(new AnonymousAnalyzer(), "llenges", "llenges");
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            tokenizer.SetEnableChecks(false);
            return new TokenStreamComponents(tokenizer, new OffsetLimitTokenFilter(tokenizer, 10));
        }
    }
}
