namespace Lucene.Analysis.Hunspell;

public class TestFlagNum : StemmerTestBase
{
    public TestFlagNum()
    {
        Init("flagnum.aff", "flagnum.dic");
    }

    public virtual void TestNumFlags()
    {
        AssertStemsTo("foo", "foo");
        AssertStemsTo("foos", "foo");
        AssertStemsTo("fooss");
    }
}
