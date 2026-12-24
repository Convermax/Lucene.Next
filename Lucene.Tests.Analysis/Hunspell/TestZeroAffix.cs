namespace Lucene.Analysis.Hunspell;

public class TestZeroAffix : StemmerTestBase
{
    public TestZeroAffix()
    {
        Init("zeroaffix.aff", "zeroaffix.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("drink", "drinksierranevada");
    }
}
