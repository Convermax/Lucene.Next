namespace Lucene.Analysis.Hunspell;

public class TestDoubleEscape : StemmerTestBase
{
    public TestDoubleEscape()
    {
        Init("double-escaped.aff", "double-escaped.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("adubo", "adubar");
    }
}
