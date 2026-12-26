using Lucene.Tests.Util;

namespace Lucene.Search.Spell;

public class TestLevenshteinDistance : LuceneTestCase
{
    private IStringDistance sd = new LevenshteinDistance();

    public virtual void TestGetDistance()
    {
        float d = sd.GetDistance("al", "al");
        AssertEquals(d, 1.0F, 0.001);
        d = sd.GetDistance("martha", "marhta");
        AssertEquals(d, 0.6666, 0.001);
        d = sd.GetDistance("jones", "johnson");
        AssertEquals(d, 0.4285, 0.001);
        d = sd.GetDistance("abcvwxyz", "cabvwxyz");
        AssertEquals(d, 0.75, 0.001);
        d = sd.GetDistance("dwayne", "duane");
        AssertEquals(d, 0.666, 0.001);
        d = sd.GetDistance("dixon", "dicksonx");
        AssertEquals(d, 0.5, 0.001);
        d = sd.GetDistance("six", "ten");
        AssertEquals(d, 0, 0.001);
        float d1 = sd.GetDistance("zac ephron", "zac efron");
        float d2 = sd.GetDistance("zac ephron", "kai ephron");
        AssertEquals(d1, d2, 0.001);
        d1 = sd.GetDistance("brittney spears", "britney spears");
        d2 = sd.GetDistance("brittney spears", "brittney startzman");
        AssertTrue(d1 > d2);
    }

    public virtual void TestEmpty()
    {
        float d = sd.GetDistance("", "al");
        AssertEquals(d, 0.0F, 0.001);
    }
}
