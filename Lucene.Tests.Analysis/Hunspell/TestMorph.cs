namespace Lucene.Analysis.Hunspell;

public class TestMorph : StemmerTestBase
{
    public TestMorph()
    {
        Init("morph.aff", "morph.dic");
    }

    public virtual void TestExamples()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("drinkableable");
    }
}
