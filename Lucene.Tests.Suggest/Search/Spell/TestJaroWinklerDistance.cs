using Lucene.Tests.Util;

namespace Lucene.Search.Spell;

public class TestJaroWinklerDistance : LuceneTestCase
{
    private IStringDistance sd = new JaroWinklerDistance();

    public virtual void TestGetDistance()
    {
        float d = sd.GetDistance("al", "al");
        AssertTrue(d == 1.0F);
        d = sd.GetDistance("martha", "marhta");
        AssertTrue(d > 0.961 && d < 0.962);
        d = sd.GetDistance("jones", "johnson");
        AssertTrue(d > 0.832 && d < 0.833);
        d = sd.GetDistance("abcvwxyz", "cabvwxyz");
        AssertTrue(d > 0.958 && d < 0.959);
        d = sd.GetDistance("dwayne", "duane");
        AssertTrue(d > 0.84 && d < 0.841);
        d = sd.GetDistance("dixon", "dicksonx");
        AssertTrue(d > 0.813 && d < 0.814);
        d = sd.GetDistance("fvie", "ten");
        AssertTrue(d == 0F);
        float d1 = sd.GetDistance("zac ephron", "zac efron");
        float d2 = sd.GetDistance("zac ephron", "kai ephron");
        AssertTrue(d1 > d2);
        d1 = sd.GetDistance("brittney spears", "britney spears");
        d2 = sd.GetDistance("brittney spears", "brittney startzman");
        AssertTrue(d1 > d2);
    }
}
