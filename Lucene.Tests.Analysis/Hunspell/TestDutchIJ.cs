namespace Lucene.Analysis.Hunspell;

public class TestDutchIJ : StemmerTestBase
{
    public TestDutchIJ()
    {
        Init("IJ.aff", "IJ.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("ijs", "ijs");
        AssertStemsTo("IJs", "ijs");
    }
}
