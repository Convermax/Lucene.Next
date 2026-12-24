using J2N;
using Lucene.Tests.Util;

namespace Lucene.Internal.Tests;

public class TestTestSecrets : LuceneTestCase
{
    public virtual void TestCallerOfGetter()
    {
        IllegalCallerException expected = ExpectThrows<IllegalCallerException>(typeof(IllegalCallerException), TestTestSecrets.IllegalCaller);
        AssertEquals("Lucene TestSecrets can only be used by the test-framework.", expected.GetMessage());
    }

    private static void IllegalCaller()
    {
        TestSecrets.GetIndexWriterAccess();
    }

    public virtual void TestCannotSet()
    {
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetIndexWriterAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetConcurrentMergeSchedulerAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetIndexPackageAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetSegmentReaderAccess(null)));
        ExpectThrows(typeof(IllegalCallerException), (() => TestSecrets.SetFilterInputIndexAccess(null)));
    }
}
