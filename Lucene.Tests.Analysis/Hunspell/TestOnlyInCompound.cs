namespace Lucene.Analysis.Hunspell;

public class TestOnlyInCompound : StemmerTestBase
{
    public TestOnlyInCompound()
    {
        Init("onlyincompound.aff", "onlyincompound.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("drinked");
        AssertStemsTo("predrink");
        AssertStemsTo("predrinked");
        AssertStemsTo("walk");
    }
}
