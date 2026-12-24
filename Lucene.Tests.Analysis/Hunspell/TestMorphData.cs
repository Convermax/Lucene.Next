namespace Lucene.Analysis.Hunspell;

public class TestMorphData : StemmerTestBase
{
    public TestMorphData()
    {
        Init("morphdata.aff", "morphdata.dic");
    }

    public virtual void TestStemming()
    {
        AssertStemsTo("feet", "foot");
        AssertStemsTo("feetscratcher", "foot");
        AssertStemsTo("work", "workverb", "worknoun");
        AssertStemsTo("works", "workverb", "worknoun");
        AssertStemsTo("notspecial", "notspecial");
        AssertStemsTo("simplenoun", "simplenoun");
        AssertStemsTo("simplenouns", "simplenoun");
        AssertStemsTo("simplenounscratcher");
    }
}
