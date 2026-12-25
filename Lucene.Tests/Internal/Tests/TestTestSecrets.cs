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
        _ = TestSecrets.IndexWriterAccess;
    }

    public virtual void TestCannotSet()
    {
        ExpectThrows(typeof(IllegalCallerException), () => TestSecrets.IndexWriterAccess = null);
        ExpectThrows(typeof(IllegalCallerException), () => TestSecrets.ConcurrentMergeSchedulerAccess = null);
        ExpectThrows(typeof(IllegalCallerException), () => TestSecrets.IndexPackageAccess = null);
        ExpectThrows(typeof(IllegalCallerException), () => TestSecrets.SegmentReaderAccess = null);
        ExpectThrows(typeof(IllegalCallerException), () => TestSecrets.FilterInputIndexAccess = null);
    }
}
