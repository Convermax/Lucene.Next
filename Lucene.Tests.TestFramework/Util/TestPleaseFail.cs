using J2N;

namespace Lucene.Tests.Util;

public class TestPleaseFail : LuceneTestCase
{
    public virtual void TestFail()
    {
        DummyAssert.AssertNull("(intentional failure)", DummySystem.GetProperty("please.fail"));
    }

    public virtual void TestError()
    {
        if (DummySystem.GetProperty("please.fail") != null)
        {
            throw new Exception("(intentional error)");
        }
    }
}
