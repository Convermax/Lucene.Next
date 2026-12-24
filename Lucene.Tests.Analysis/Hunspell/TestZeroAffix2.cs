namespace Lucene.Analysis.Hunspell;

public class TestZeroAffix2 : StemmerTestBase
{
    public TestZeroAffix2()
    {
        Init("zeroaffix2.aff", "zeroaffix2.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("b", "beer");
    }
}
