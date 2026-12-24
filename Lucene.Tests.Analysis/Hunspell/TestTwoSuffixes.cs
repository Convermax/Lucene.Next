namespace Lucene.Analysis.Hunspell;

public class TestTwoSuffixes : StemmerTestBase
{
    public TestTwoSuffixes()
    {
        Init("twosuffixes.aff", "twosuffixes.dic");
    }

    public virtual void TestExamples()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("drinkableable");
        AssertStemsTo("drinkss");
    }
}
