namespace Lucene.Analysis.Hunspell;

public class TestHomonyms : StemmerTestBase
{
    public TestHomonyms()
    {
        Init("homonyms.aff", "homonyms.dic");
    }

    public virtual void TestExamples()
    {
        AssertStemsTo("works", "work", "work");
    }
}
