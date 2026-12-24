namespace Lucene.Analysis.Hunspell;

public class TestMorphAlias : StemmerTestBase
{
    public TestMorphAlias()
    {
        Init("morphalias.aff", "morphalias.dic");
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
