using Lucene.Tests.Store;
using Lucene.Util;

namespace Lucene.Store;

public class TestSimpleFSLockFactory : BaseLockFactoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return NewFSDirectory(path, SimpleFSLockFactory.INSTANCE);
    }

    /// <summary>
    /// delete the lockfile and test ensureValid fails
    /// </summary>
    public virtual void TestDeleteLockFile()
    {
        Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        try
        {
            Lucene.Store.Lock @lock = dir.ObtainLock("test.lock");
            @lock.EnsureValid();
            try
            {
                dir.DeleteFile("test.lock");
            }
            catch (Exception e)
            {
                // we can't delete a file for some reason, just clean up and assume the test.
                IOUtils.CloseWhileHandlingException(@lock);
                AssumeNoException("test requires the ability to delete a locked file", e);
            }

            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                @lock.EnsureValid();
            }));
            IOUtils.CloseWhileHandlingException(@lock);
        }
        finally
        {
            // Do this in finally clause in case the assumeNoException is false:
            dir.Dispose();
        }
    }
}
