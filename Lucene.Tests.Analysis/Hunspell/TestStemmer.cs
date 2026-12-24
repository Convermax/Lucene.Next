namespace Lucene.Analysis.Hunspell;

public class TestStemmer : StemmerTestBase
{
    public TestStemmer()
    {
        Init("simple.aff", "simple.dic");
    }

    public virtual void TestSimpleSuffix()
    {
        AssertStemsTo("lucene", "lucene", "lucen");
        AssertStemsTo("mahoute", "mahout");
    }

    public virtual void TestSimplePrefix()
    {
        AssertStemsTo("solr", "olr");
    }

    public virtual void TestRecursiveSuffix()
    {
        // we should not recurse here, as the suffix has no continuation!
        AssertStemsTo("abcd");
    }

    // all forms unmunched from dictionary
    public virtual void TestAllStems()
    {
        AssertStemsTo("ab", "ab");
        AssertStemsTo("abc", "ab");
        AssertStemsTo("apach", "apach");
        AssertStemsTo("apache", "apach");
        AssertStemsTo("foo", "foo", "foo");
        AssertStemsTo("food", "foo");
        AssertStemsTo("foos", "foo");
        AssertStemsTo("lucen", "lucen");
        AssertStemsTo("lucene", "lucen", "lucene");
        AssertStemsTo("mahout", "mahout");
        AssertStemsTo("mahoute", "mahout");
        AssertStemsTo("moo", "moo");
        AssertStemsTo("mood", "moo");
        AssertStemsTo("olr", "olr");
        AssertStemsTo("solr", "olr");
    }

    // some bogus stuff that should not stem (empty lists)!
    public virtual void TestBogusStems()
    {
        AssertStemsTo("abs");
        AssertStemsTo("abe");
        AssertStemsTo("sab");
        AssertStemsTo("sapach");
        AssertStemsTo("sapache");
        AssertStemsTo("apachee");
        AssertStemsTo("sfoo");
        AssertStemsTo("sfoos");
        AssertStemsTo("fooss");
        AssertStemsTo("lucenee");
        AssertStemsTo("solre");
    }
}
