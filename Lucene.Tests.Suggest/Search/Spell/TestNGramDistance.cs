using Lucene.Tests.Util;

namespace Lucene.Search.Spell;

public class TestNGramDistance : LuceneTestCase
{
    public virtual void TestGetDistance1()
    {
        IStringDistance nsd = new NGramDistance(1);
        float d = nsd.GetDistance("al", "al");
        AssertEquals(d, 1.0F, 0.001);
        d = nsd.GetDistance("a", "a");
        AssertEquals(d, 1.0F, 0.001);
        d = nsd.GetDistance("b", "a");
        AssertEquals(d, 0.0F, 0.001);
        d = nsd.GetDistance("martha", "marhta");
        AssertEquals(d, 0.6666, 0.001);
        d = nsd.GetDistance("jones", "johnson");
        AssertEquals(d, 0.4285, 0.001);
        d = nsd.GetDistance("natural", "contrary");
        AssertEquals(d, 0.25, 0.001);
        d = nsd.GetDistance("abcvwxyz", "cabvwxyz");
        AssertEquals(d, 0.75, 0.001);
        d = nsd.GetDistance("dwayne", "duane");
        AssertEquals(d, 0.666, 0.001);
        d = nsd.GetDistance("dixon", "dicksonx");
        AssertEquals(d, 0.5, 0.001);
        d = nsd.GetDistance("six", "ten");
        AssertEquals(d, 0, 0.001);
        float d1 = nsd.GetDistance("zac ephron", "zac efron");
        float d2 = nsd.GetDistance("zac ephron", "kai ephron");
        AssertEquals(d1, d2, 0.001);
        d1 = nsd.GetDistance("brittney spears", "britney spears");
        d2 = nsd.GetDistance("brittney spears", "brittney startzman");
        AssertTrue(d1 > d2);
        d1 = nsd.GetDistance("12345678", "12890678");
        d2 = nsd.GetDistance("12345678", "72385698");
        AssertEquals(d1, d2, 001);
    }

    public virtual void TestGetDistance2()
    {
        IStringDistance sd = new NGramDistance(2);
        float d = sd.GetDistance("al", "al");
        AssertEquals(d, 1.0F, 0.001);
        d = sd.GetDistance("a", "a");
        AssertEquals(d, 1.0F, 0.001);
        d = sd.GetDistance("b", "a");
        AssertEquals(d, 0.0F, 0.001);
        d = sd.GetDistance("a", "aa");
        AssertEquals(d, 0.5F, 0.001);
        d = sd.GetDistance("martha", "marhta");
        AssertEquals(d, 0.6666, 0.001);
        d = sd.GetDistance("jones", "johnson");
        AssertEquals(d, 0.4285, 0.001);
        d = sd.GetDistance("natural", "contrary");
        AssertEquals(d, 0.25, 0.001);
        d = sd.GetDistance("abcvwxyz", "cabvwxyz");
        AssertEquals(d, 0.625, 0.001);
        d = sd.GetDistance("dwayne", "duane");
        AssertEquals(d, 0.5833, 0.001);
        d = sd.GetDistance("dixon", "dicksonx");
        AssertEquals(d, 0.5, 0.001);
        d = sd.GetDistance("six", "ten");
        AssertEquals(d, 0, 0.001);
        float d1 = sd.GetDistance("zac ephron", "zac efron");
        float d2 = sd.GetDistance("zac ephron", "kai ephron");
        AssertTrue(d1 > d2);
        d1 = sd.GetDistance("brittney spears", "britney spears");
        d2 = sd.GetDistance("brittney spears", "brittney startzman");
        AssertTrue(d1 > d2);
        d1 = sd.GetDistance("0012345678", "0012890678");
        d2 = sd.GetDistance("0012345678", "0072385698");
        AssertEquals(d1, d2, 0.001);
    }

    public virtual void TestGetDistance3()
    {
        IStringDistance sd = new NGramDistance(3);
        float d = sd.GetDistance("al", "al");
        AssertEquals(d, 1.0F, 0.001);
        d = sd.GetDistance("a", "a");
        AssertEquals(d, 1.0F, 0.001);
        d = sd.GetDistance("b", "a");
        AssertEquals(d, 0.0F, 0.001);
        d = sd.GetDistance("martha", "marhta");
        AssertEquals(d, 0.7222, 0.001);
        d = sd.GetDistance("jones", "johnson");
        AssertEquals(d, 0.4762, 0.001);
        d = sd.GetDistance("natural", "contrary");
        AssertEquals(d, 0.2083, 0.001);
        d = sd.GetDistance("abcvwxyz", "cabvwxyz");
        AssertEquals(d, 0.5625, 0.001);
        d = sd.GetDistance("dwayne", "duane");
        AssertEquals(d, 0.5277, 0.001);
        d = sd.GetDistance("dixon", "dicksonx");
        AssertEquals(d, 0.4583, 0.001);
        d = sd.GetDistance("six", "ten");
        AssertEquals(d, 0, 0.001);
        float d1 = sd.GetDistance("zac ephron", "zac efron");
        float d2 = sd.GetDistance("zac ephron", "kai ephron");
        AssertTrue(d1 > d2);
        d1 = sd.GetDistance("brittney spears", "britney spears");
        d2 = sd.GetDistance("brittney spears", "brittney startzman");
        AssertTrue(d1 > d2);
        d1 = sd.GetDistance("0012345678", "0012890678");
        d2 = sd.GetDistance("0012345678", "0072385698");
        AssertTrue(d1 < d2);
    }

    public virtual void TestEmpty()
    {
        IStringDistance nsd = new NGramDistance(1);
        float d = nsd.GetDistance("", "al");
        AssertEquals(d, 0.0F, 0.001);
    }
}
