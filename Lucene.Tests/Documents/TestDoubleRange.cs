using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestDoubleRange : LuceneTestCase
{
    public virtual void TestToString()
    {
        DoubleRange range = new DoubleRange("foo", new double[] { 0.1, 1.1, 2.1, 3.1 }, new double[] { .2, 1.2, 2.2, 3.2 });
        AssertEquals("DoubleRange <foo: [0.1 : 0.2] [1.1 : 1.2] [2.1 : 2.2] [3.1 : 3.2]>", range.ToString());
    }
}
