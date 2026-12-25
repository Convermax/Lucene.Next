using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestTotalHits : LuceneTestCase
{
    public virtual void TestEqualsAndHashcode()
    {
        TotalHits totalHits1 = RandomTotalHits();
        AssertFalse(totalHits1.Equals(null));
        AssertFalse(totalHits1.Equals(totalHits1.Value));
        AssertEquals(totalHits1, totalHits1);
        AssertEquals(totalHits1.GetHashCode(), totalHits1.GetHashCode());
        TotalHits totalHits2 = new TotalHits(totalHits1.Value, totalHits1.Relation);
        AssertEquals(totalHits1, totalHits2);
        AssertEquals(totalHits2, totalHits1);
        AssertEquals(totalHits1.GetHashCode(), totalHits2.GetHashCode());
        TotalHits totalHits4 = RandomTotalHits();
        if (totalHits4.Value == totalHits1.Value && totalHits4.Relation == totalHits1.Relation)
        {
            AssertEquals(totalHits1, totalHits4);
            AssertEquals(totalHits2, totalHits4);
            AssertEquals(totalHits1.GetHashCode(), totalHits4.GetHashCode());
            AssertEquals(totalHits2.GetHashCode(), totalHits4.GetHashCode());
        }
        else
        {
            AssertNotEquals(totalHits1, totalHits4);
            AssertNotEquals(totalHits2, totalHits4);
            AssertNotEquals(totalHits1.GetHashCode(), totalHits4.GetHashCode());
            AssertNotEquals(totalHits2.GetHashCode(), totalHits4.GetHashCode());
        }
    }

    private static TotalHits RandomTotalHits()
    {
        long value = RandomizedTest.RandomLongBetween(0, long.MaxValue);
        TotalHitsRelation relation = RandomizedTest.RandomFrom(Enum.GetValues<TotalHitsRelation>());
        return new TotalHits(value, relation);
    }
}
