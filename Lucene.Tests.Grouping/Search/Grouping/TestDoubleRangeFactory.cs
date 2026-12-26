using Lucene.Tests.Util;

namespace Lucene.Search.Grouping;

public class TestDoubleRangeFactory : LuceneTestCase
{
    public virtual void Test()
    {
        DoubleRangeFactory factory = new DoubleRangeFactory(10, 10, 50);
        DoubleRange scratch = new DoubleRange(0, 0);

        AssertEquals(new DoubleRange(double.Epsilon, 10), factory.GetRange(4, scratch));
        AssertEquals(new DoubleRange(10, 20), factory.GetRange(10, scratch));
        AssertEquals(new DoubleRange(20, 30), factory.GetRange(20, scratch));
        AssertEquals(new DoubleRange(10, 20), factory.GetRange(15, scratch));
        AssertEquals(new DoubleRange(30, 40), factory.GetRange(35, scratch));
        AssertEquals(new DoubleRange(50, double.MaxValue), factory.GetRange(50, scratch));
        AssertEquals(new DoubleRange(50, double.MaxValue), factory.GetRange(500, scratch));
    }
}
