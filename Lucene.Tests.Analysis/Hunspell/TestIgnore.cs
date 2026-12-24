namespace Lucene.Analysis.Hunspell;

public class TestIgnore : StemmerTestBase
{
    public TestIgnore()
    {
        Init("ignore.aff", "ignore.dic");
    }

    public virtual void TestExamples()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("dr'ink-able", "drink");
        AssertStemsTo("drank-able", "drank");
        AssertStemsTo("'-'-'-");
    }
}
