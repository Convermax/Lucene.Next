using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestLongRange : LuceneTestCase
{
    public virtual void TestToString()
    {
        LongRange range = new LongRange("foo", new long[] { 1, 11, 21, 31 }, new long[] { 2, 12, 22, 32 });
        AssertEquals("LongRange <foo: [1 : 2] [11 : 12] [21 : 22] [31 : 32]>", range.ToString());
    }
}
