namespace Lucene.Analysis.Hunspell;

public class TestKeepCase : StemmerTestBase
{
    public TestKeepCase()
    {
        Init("keepcase.aff", "keepcase.dic");
    }

    public virtual void TestPossibilities()
    {
        AssertStemsTo("drink", "drink");
        AssertStemsTo("Drink", "drink");
        AssertStemsTo("DRINK", "drink");
        AssertStemsTo("drinks", "drink");
        AssertStemsTo("Drinks", "drink");
        AssertStemsTo("DRINKS", "drink");
        AssertStemsTo("walk", "walk");
        AssertStemsTo("walks", "walk");
        AssertStemsTo("Walk", "walk");
        AssertStemsTo("Walks", "walk");
        AssertStemsTo("WALKS", "walk");
        AssertStemsTo("test", "test");
        AssertStemsTo("Test", "test");
        AssertStemsTo("TEST", "test");
        // dotted stems differ form "hunspell -s", but in a controversial way,
        // and most importantly stem presence is the same
        AssertStemsTo("baz.", "baz.");
        AssertStemsTo("Baz.", "baz.");
        AssertStemsTo("Quux.", "Quux.");
        AssertStemsTo("QUUX.", "Quux.");
        AssertStemsTo("Ways", "way", "ways");
        AssertStemsTo("WAYS", "way", "ways");
    }
}
