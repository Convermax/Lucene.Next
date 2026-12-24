namespace Lucene.Analysis.Hunspell;

public class TestAllCaps : StemmerTestBase
{
    public TestAllCaps()
    {
        Init("allcaps.aff", "allcaps.dic");
    }

    public virtual void TestGood()
    {
        AssertStemsTo("OpenOffice.org", "OpenOffice.org");
        AssertStemsTo("UNICEF's", "UNICEF");
        AssertStemsTo("L'Afrique", "Afrique");
        AssertStemsTo("L'AFRIQUE", "Afrique");
        // Hunspell returns these title-cased stems, so for consistency we do, too
        AssertStemsTo("OPENOFFICE.ORG", "Openoffice.org");
        AssertStemsTo("UNICEF'S", "Unicef");
    }

    public virtual void TestWrong()
    {
        // "hunspell -s" still stems them
        AssertStemsTo("Openoffice.org", "Openoffice.org");
        AssertStemsTo("Unicef", "Unicef");
        AssertStemsTo("Unicef's", "Unicef");
    }
}
