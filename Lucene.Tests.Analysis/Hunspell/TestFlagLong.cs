namespace Lucene.Analysis.Hunspell;

public class TestFlagLong : StemmerTestBase
{
    public TestFlagLong()
    {
        Init("flaglong.aff", "flaglong.dic");
    }

    public virtual void TestLongFlags()
    {
        AssertStemsTo("foo", "foo");
        AssertStemsTo("foos", "foo");
        AssertStemsTo("fooss");
        AssertStemsTo("foobogus");
    }
}
