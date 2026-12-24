namespace Lucene.Analysis.Hunspell;

public class TestTwoFold : StemmerTestBase
{
    public TestTwoFold()
    {
        Init("twofold.aff", "morph.dic");
    }

    public virtual void TestExamples()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("drinkables", "drink");
        AssertStemsTo("drinksable");
        AssertStemsTo("drinkableable");
        AssertStemsTo("drinks");
    }
}
