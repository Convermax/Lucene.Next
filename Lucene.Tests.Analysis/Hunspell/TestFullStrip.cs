namespace Lucene.Analysis.Hunspell;

public class TestFullStrip : StemmerTestBase
{
    public TestFullStrip()
    {
        Init("fullstrip.aff", "fullstrip.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("tasty", "beer");
        AssertStemsTo("as", "a");
        AssertStemsTo("s");
    }
}
