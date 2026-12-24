using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestFloatRange : LuceneTestCase
{
    public virtual void TestToString()
    {
        FloatRange range = new FloatRange("foo", new float[] { 0.1F, 1.1F, 2.1F, 3.1F }, new float[] { 0.2F, 1.2F, 2.2F, 3.2F });
        AssertEquals("FloatRange <foo: [0.1 : 0.2] [1.1 : 1.2] [2.1 : 2.2] [3.1 : 3.2]>", range.ToString());
    }
}
