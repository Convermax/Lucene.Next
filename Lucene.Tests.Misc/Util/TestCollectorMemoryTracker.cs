using Lucene.Tests.Util;

namespace Lucene.Misc.Util;

public class TestCollectorMemoryTracker : LuceneTestCase
{
    public virtual void TestAdditionsAndDeletions()
    {
        // 100 Bytes
        long perCollectorMemoryLimit = 100;
        CollectorMemoryTracker collectorMemoryTracker = new CollectorMemoryTracker("testMemoryTracker", perCollectorMemoryLimit);
        collectorMemoryTracker.UpdateBytes(50);
        AssertEquals(collectorMemoryTracker.GetBytes(), 50);
        collectorMemoryTracker.UpdateBytes(-30);
        AssertEquals(collectorMemoryTracker.GetBytes(), 20);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            collectorMemoryTracker.UpdateBytes(130);
        }));
        collectorMemoryTracker.UpdateBytes(-110);
        AssertEquals(collectorMemoryTracker.GetBytes(), 40);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            collectorMemoryTracker.UpdateBytes(-90);
        }));
    }
}
