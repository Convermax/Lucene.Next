namespace Lucene.Tests.Util;

public class TestPleaseFail : LuceneTestCase
{
    public virtual void TestFail()
    {
        JUnitAssert.AssertNull("(intentional failure)", JavaSystem.GetProperty("please.fail"));
    }

    public virtual void TestError()
    {
        if (JavaSystem.GetProperty("please.fail") != null)
        {
            throw new Exception("(intentional error)");
        }
    }
}
