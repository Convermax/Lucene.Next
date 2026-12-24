using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Miscellaneous;

public class TestLimitTokenCountFilter : BaseTokenStreamTestCase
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
            TokenStream stream = new LimitTokenCountFilter(tokenizer, 3, consumeAll);
            AssertTokenStreamContents(stream, new string[] { "A1", "B2", "C3" });
        }
    }

    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new LimitTokenCountFilter(WhitespaceMockTokenizer("A1 B2 C3 D4 E5 F6"), -1);
        }));
    }
}
