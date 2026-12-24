using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLimitTokenOffsetFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("A1 B2 C3 D4 E5 F6");
            tokenizer.SetEnableChecks(consumeAll);
            // note with '3', this test would fail if erroneously the filter used endOffset instead
            TokenStream stream = new LimitTokenOffsetFilter(tokenizer, 3, consumeAll);
            AssertTokenStreamContents(stream, new string[] { "A1", "B2" });
        }
    }

    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new LimitTokenOffsetFilter(WhitespaceMockTokenizer("A1 B2 C3 D4 E5 F6"), -1);
        }));
    }
}
