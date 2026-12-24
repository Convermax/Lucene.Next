namespace Lucene.Analysis.Hunspell;

public class TestNeedAffix : StemmerTestBase
{
    public TestNeedAffix()
    {
        Init("needaffix.aff", "needaffix.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("walk");
        AssertStemsTo("walks", "walk");
        AssertStemsTo("prewalk", "walk");
        AssertStemsTo("prewalks", "walk");
        AssertStemsTo("test");
        AssertStemsTo("pretest");
        AssertStemsTo("tests");
        AssertStemsTo("pretests");
    }
}
