namespace Lucene.Analysis.Hunspell;

public class TestOptionalCondition : StemmerTestBase
{
    public TestOptionalCondition()
    {
        Init("optional-condition.aff", "condition.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("hello", "hello");
        AssertStemsTo("try", "try");
        AssertStemsTo("tried", "try");
        AssertStemsTo("work", "work");
        AssertStemsTo("worked", "work");
        AssertStemsTo("rework", "work");
        AssertStemsTo("reworked", "work");
        AssertStemsTo("retried");
        AssertStemsTo("workied");
        AssertStemsTo("tryed");
        AssertStemsTo("tryied");
        AssertStemsTo("helloed");
    }
}
