namespace Lucene.Analysis.Hunspell;

public class TestComplexPrefix : StemmerTestBase
{
    public TestComplexPrefix()
    {
        Init("complexprefix.aff", "complexprefix.dic");
    }

    public virtual void TestPrefixes()
    {
        AssertStemsTo("ptwofoo", "foo");
        AssertStemsTo("poneptwofoo", "foo");
        AssertStemsTo("foosuf", "foo");
        AssertStemsTo("ptwofoosuf", "foo");
        AssertStemsTo("poneptwofoosuf", "foo");
        AssertStemsTo("ponefoo");
        AssertStemsTo("ponefoosuf");
        AssertStemsTo("ptwoponefoo");
        AssertStemsTo("ptwoponefoosuf");
    }
}
