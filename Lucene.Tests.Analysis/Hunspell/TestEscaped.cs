namespace Lucene.Analysis.Hunspell;

public class TestEscaped : StemmerTestBase
{
    public TestEscaped()
    {
        Init("escaped.aff", "escaped.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("/", "/");
        AssertStemsTo("works", "work");
        AssertStemsTo("work", "work");
        AssertStemsTo("R2/D2", "R2/D2", "R2/d2");
        AssertStemsTo("R2/D2s", "R2/D2");
        AssertStemsTo("N/A", "N/A");
        AssertStemsTo("N/As");
        AssertStemsTo("/", "/");
        AssertStemsTo("/a", "/a");
        AssertStemsTo("//");
    }
}
