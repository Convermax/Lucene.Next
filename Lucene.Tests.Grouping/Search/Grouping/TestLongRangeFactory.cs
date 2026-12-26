using Lucene.Tests.Util;

namespace Lucene.Search.Grouping;

public class TestLongRangeFactory : LuceneTestCase
{
    public virtual void Test()
    {
        LongRangeFactory factory = new LongRangeFactory(10, 10, 50);
        LongRange scratch = new LongRange(0, 0);

        AssertEquals(new LongRange(long.MinValue, 10), factory.GetRange(4, scratch));
        AssertEquals(new LongRange(10, 20), factory.GetRange(10, scratch));
        AssertEquals(new LongRange(20, 30), factory.GetRange(20, scratch));
        AssertEquals(new LongRange(10, 20), factory.GetRange(15, scratch));
        AssertEquals(new LongRange(30, 40), factory.GetRange(35, scratch));
        AssertEquals(new LongRange(50, long.MaxValue), factory.GetRange(50, scratch));
        AssertEquals(new LongRange(50, long.MaxValue), factory.GetRange(500, scratch));
    }
}
