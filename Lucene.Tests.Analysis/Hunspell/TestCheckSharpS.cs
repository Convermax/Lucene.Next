namespace Lucene.Analysis.Hunspell;

public class TestCheckSharpS : StemmerTestBase
{
    public TestCheckSharpS()
    {
        Init("checksharps.aff", "checksharps.dic");
    }

    public virtual void TestSharpS()
    {
        AssertStemsTo("Müßig", "müßig");
        AssertStemsTo("MÜSSIG", "müßig");
        AssertStemsTo("Müssig");
        AssertStemsTo("PROZESSIONSSTRASSE", "Prozessionsstraße");
    }
}
