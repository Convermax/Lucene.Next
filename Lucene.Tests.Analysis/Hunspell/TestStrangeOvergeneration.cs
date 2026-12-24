namespace Lucene.Analysis.Hunspell;

public class TestStrangeOvergeneration : StemmerTestBase
{
    public TestStrangeOvergeneration()
    {
        Init("strange-overgeneration.aff", "strange-overgeneration.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("btasty", "beer");
        AssertStemsTo("tasty");
        AssertStemsTo("yuck");
        AssertStemsTo("foo");
    }
}
