namespace Lucene.Analysis.Hunspell;

public class TestSpaces : StemmerTestBase
{
    public TestSpaces()
    {
        Init("spaces.aff", "spaces.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("four", "four");
        AssertStemsTo("fours", "four");
        AssertStemsTo("five", "five");
        AssertStemsTo("forty four", "forty four");
        AssertStemsTo("forty fours", "forty four");
        AssertStemsTo("forty five", "forty five");
        AssertStemsTo("fifty", "50");
        AssertStemsTo("fiftys", "50");
        AssertStemsTo("sixty", "60");
        AssertStemsTo("sixty four", "64");
        AssertStemsTo("fifty four", "54");
        AssertStemsTo("fifty fours", "54");
    }
}
