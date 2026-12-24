using J2N;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Store;

public class TestSleepingLockWrapper : BaseLockFactoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        long lockWaitTimeout = TestUtil.NextLong(Random(), 20, 100);
        long pollInterval = TestUtil.NextLong(Random(), 2, 10);
        int which = Random().NextInt(3);
        switch (which)
        {
            case 0:
                return new SleepingLockWrapper(NewDirectory(Random(), new SingleInstanceLockFactory()), lockWaitTimeout, pollInterval);
            case 1:
                return new SleepingLockWrapper(NewFSDirectory(path), lockWaitTimeout, pollInterval);
            default:
                return new SleepingLockWrapper(NewFSDirectory(path), lockWaitTimeout, pollInterval);
                break;
        }
    } // TODO: specific tests to this impl
}
