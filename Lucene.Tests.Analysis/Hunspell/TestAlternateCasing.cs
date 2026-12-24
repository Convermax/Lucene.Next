namespace Lucene.Analysis.Hunspell;

public class TestAlternateCasing : StemmerTestBase
{
    public TestAlternateCasing()
    {
        Init("alternate-casing.aff", "alternate-casing.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("DRİNK", "drink");
        AssertStemsTo("DRINK");
        AssertStemsTo("drinki", "drink");
        AssertStemsTo("DRİNKİ", "drink");
        AssertStemsTo("DRİNKI");
        AssertStemsTo("DRINKI");
        AssertStemsTo("DRINKİ");
        AssertStemsTo("idrink", "drink");
        AssertStemsTo("İDRİNK", "drink");
        AssertStemsTo("IDRİNK");
        AssertStemsTo("IDRINK");
        AssertStemsTo("İDRINK");
        AssertStemsTo("idrinki", "drink");
        AssertStemsTo("İDRİNKİ", "drink");
        AssertStemsTo("rıver", "rıver");
        AssertStemsTo("RIVER", "rıver");
        AssertStemsTo("RİVER");
        AssertStemsTo("rıverı", "rıver");
        AssertStemsTo("RIVERI", "rıver");
        AssertStemsTo("RİVERI");
        AssertStemsTo("RİVERİ");
        AssertStemsTo("RIVERİ");
        AssertStemsTo("ırıver", "rıver");
        AssertStemsTo("IRIVER", "rıver");
        AssertStemsTo("IRİVER");
        AssertStemsTo("İRİVER");
        AssertStemsTo("İRIVER");
        AssertStemsTo("ırıverı", "rıver");
        AssertStemsTo("IRIVERI", "rıver");
        AssertStemsTo("Irıverı", "rıver");
    }
}
