namespace Lucene.Analysis.Hunspell;

public class TestConv : StemmerTestBase
{
    public TestConv()
    {
        Init("conv.aff", "conv.dic");
    }

    public virtual void TestConversion()
    {
        AssertStemsTo("drink", "drInk");
        AssertStemsTo("drInk", "drInk");
        AssertStemsTo("drInkAble", "drInk");
        AssertStemsTo("drInkABle", "drInk");
        AssertStemsTo("drinkABle", "drInk");
    }
}
