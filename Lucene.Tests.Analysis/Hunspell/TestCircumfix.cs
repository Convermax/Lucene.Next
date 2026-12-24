namespace Lucene.Analysis.Hunspell;

public class TestCircumfix : StemmerTestBase
{
    public TestCircumfix()
    {
        Init("circumfix.aff", "circumfix.dic");
    }

    public virtual void DoTestCircumfix()
    {
        AssertStemsTo("nagy", "nagy");
        AssertStemsTo("nagyobb", "nagy");
        AssertStemsTo("legnagyobb", "nagy");
        AssertStemsTo("legeslegnagyobb", "nagy");
        AssertStemsTo("nagyobbobb");
        AssertStemsTo("legnagy");
        AssertStemsTo("legeslegnagy");
    }
}
