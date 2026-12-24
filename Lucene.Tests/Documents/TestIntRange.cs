using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestIntRange : LuceneTestCase
{
    public virtual void TestToString()
    {
        IntRange range = new IntRange("foo", new int[] { 1, 11, 21, 31 }, new int[] { 2, 12, 22, 32 });
        AssertEquals("IntRange <foo: [1 : 2] [11 : 12] [21 : 22] [31 : 32]>", range.ToString());
    }
}
