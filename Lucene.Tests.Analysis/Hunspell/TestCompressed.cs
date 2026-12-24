namespace Lucene.Analysis.Hunspell;

public class TestCompressed : StemmerTestBase
{
    public TestCompressed()
    {
        Init("compressed.aff", "compressed.dic");
    }

    public virtual void Test()
    {
        AssertStemsTo("apach", "apach");
        AssertStemsTo("apache", "apach");
        AssertStemsTo("apachee");
        AssertStemsTo("XYZ", "XYZ", "Xyz");
        AssertStemsTo("XYZs", "XYZ");
        AssertStemsTo("XYZS", "Xyz");
        AssertStemsTo("xyz");
        AssertStemsTo("mixedCase", "mixedCase");
        AssertStemsTo("MIXEDCASE", "Mixedcase");
    }
}
