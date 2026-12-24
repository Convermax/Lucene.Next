namespace Lucene.Analysis.Hunspell;

public class TestBaseUtf : StemmerTestBase
{
    public TestBaseUtf()
    {
        Init("base_utf.aff", "base_utf.dic");
    }

    public virtual void Good()
    {
        AssertStemsTo("imply", "imply");
        AssertStemsTo("Imply", "imply");
        AssertStemsTo("IMPLY", "imply");
        AssertStemsTo("İZMİR", "İzmir");
    }

    [Fact]
    public virtual void No_dottedI_decapitalization()
    {
        AssertStemsTo("İmply");
        AssertStemsTo("İMPLY");
    }
}
