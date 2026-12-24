namespace Lucene.Analysis.Hunspell;

public class TestCondition2 : StemmerTestBase
{
    public TestCondition2()
    {
        Init("condition2.aff", "condition2.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("monopolies", "monopoly");
    }
}
