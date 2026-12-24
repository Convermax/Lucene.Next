namespace Lucene.Analysis.Hunspell;

public class TestDependencies : StemmerTestBase
{
    public TestDependencies()
    {
        Init("dependencies.aff", "dependencies.dic");
    }

    public virtual void DoTestDependencies()
    {
        AssertStemsTo("drink", "drink", "drink");
        AssertStemsTo("drinks", "drink", "drink");
        AssertStemsTo("drinkable", "drink");
        AssertStemsTo("drinkables", "drink");
        AssertStemsTo("undrinkable", "drink");
        AssertStemsTo("undrinkables", "drink");
        AssertStemsTo("undrink");
        AssertStemsTo("undrinks");
        AssertStemsTo("hydration", "hydrate");
        AssertStemsTo("dehydrate", "hydrate");
        AssertStemsTo("dehydration", "hydrate");
        AssertStemsTo("calorie", "calorie", "calorie");
        AssertStemsTo("calories", "calorie");
    }
}
