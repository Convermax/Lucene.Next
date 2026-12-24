using J2N;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Store;

public class TestNativeFSLockFactory : BaseLockFactoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return NewFSDirectory(path, NativeFSLockFactory.INSTANCE);
    }

    /// <summary>
    /// Verify NativeFSLockFactory works correctly if the lock file exists
    /// </summary>
    public virtual void TestLockFileExists()
    {
        System.IO.FileSystemInfo tempDir = CreateTempDir();
        System.IO.FileSystemInfo lockFile = tempDir.Resolve("test.lock");
        Files.CreateFile(lockFile);
        Lucene.Store.Directory dir = GetDirectory(tempDir);
        Lucene.Store.Lock l = dir.ObtainLock("test.lock");
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// release the lock and test ensureValid fails
    /// </summary>
    public virtual void TestInvalidateLock()
    {
        Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        NativeFSLockFactory.NativeFSLock @lock = (NativeFSLockFactory.NativeFSLock)(dir.ObtainLock("test.lock"));
        @lock.EnsureValid();
        @lock.@lock.Release();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            @lock.EnsureValid();
        }));
        IOUtils.CloseWhileHandlingException(@lock);
        dir.Dispose();
    }

    /// <summary>
    /// close the channel and test ensureValid fails
    /// </summary>
    public virtual void TestInvalidateChannel()
    {
        Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        NativeFSLockFactory.NativeFSLock @lock = (NativeFSLockFactory.NativeFSLock)(dir.ObtainLock("test.lock"));
        @lock.EnsureValid();
        @lock.channel.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), (() =>
        {
            @lock.EnsureValid();
        }));
        IOUtils.CloseWhileHandlingException(@lock);
        dir.Dispose();
    }

    /// <summary>
    /// delete the lockfile and test ensureValid fails
    /// </summary>
    public virtual void TestDeleteLockFile()
    {
        using (Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            AssumeFalse("we must be able to delete an open file", TestUtil.HasWindowsFS(dir));
            Lucene.Store.Lock @lock = dir.ObtainLock("test.lock");
            @lock.EnsureValid();
            dir.DeleteFile("test.lock");
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                @lock.EnsureValid();
            }));
            IOUtils.CloseWhileHandlingException(@lock);
        }
    }

    /// <summary>
    /// MockFileSystem that throws AccessDeniedException on creating test.lock
    /// </summary>
    internal class MockBadPermissionsFileSystem : FilterFileSystemProvider
    {
        public MockBadPermissionsFileSystem(FileSystem delegateInstance) : base("mockbadpermissions://", delegateInstance)
        {
        }

        public override SeekableByteChannel NewByteChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            if (path.GetFileName().ToString().Equals("test.lock"))
            {
                throw new AccessDeniedException(path.ToString(), null, "fake access denied");
            }

            return base.NewByteChannel(path, options, attrs);
        }
    }

    public virtual void TestBadPermissions()
    {
        // create a mock filesystem that will throw exc on creating test.lock
        System.IO.FileSystemInfo tmpDir = CreateTempDir();
        tmpDir = FilterPath.Unwrap(tmpDir).ToRealPath();
        FileSystem mock = new MockBadPermissionsFileSystem(tmpDir.GetFileSystem()).GetFileSystem(null);
        System.IO.FileSystemInfo mockPath = mock.GetPath(tmpDir.ToString());
        // we should get an IOException (typically NoSuchFileException but no guarantee) with
        // our fake AccessDenied added as suppressed.
        Lucene.Store.Directory dir = GetDirectory(mockPath.Resolve("indexDir"));
        System.IO.IOException expected = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            dir.ObtainLock("test.lock");
        }));
        AccessDeniedException suppressed = (AccessDeniedException)(expected.GetSuppressed()[0]);
        AssertTrue(suppressed.GetMessage().Contains("fake access denied"));
        dir.Dispose();
    }

    /// <summary>
    /// MockFileSystem that throws exception on lock and close
    /// </summary>
    internal class MockFailingCloseFileSystem : FilterFileSystemProvider
    {
        public MockFailingCloseFileSystem(FileSystem delegateInstance) : base("mockfailingclose://", delegateInstance)
        {
        }

        public override FileChannel NewFileChannel(System.IO.FileSystemInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            if (path.GetFileName().ToString().Equals("test.lock"))
            {
                return new AnonymousFilterFileChannel(base.NewFileChannel(path, options, attrs));
            }

            return base.NewFileChannel(path, options, attrs);
        }

        private sealed class AnonymousFilterFileChannel(FileChannel @delegate) : FilterFileChannel(@delegate)
        {
            public override FileLock TryLock(long position, long size, bool shared)
            {
                throw new System.IO.IOException("fake lock failure");
            }

            protected override void ImplCloseChannel()
            {
                base.ImplCloseChannel();
                throw new System.IO.IOException("fake close failure");
            }
        }
    }

    public virtual void TestSuppressedExceptionOnLockFailure()
    {
        System.IO.FileSystemInfo tmpDir = CreateTempDir();
        tmpDir = FilterPath.Unwrap(tmpDir).ToRealPath();
        FileSystem mock = new MockFailingCloseFileSystem(tmpDir.GetFileSystem()).GetFileSystem(null);
        System.IO.FileSystemInfo mockPath = mock.GetPath(tmpDir.ToString());
        Lucene.Store.Directory dir = GetDirectory(mockPath.Resolve("indexDir"));
        System.IO.IOException expected = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            dir.ObtainLock("test.lock");
        }));
        AssertEquals("fake lock failure", expected.GetMessage());
        Exception[] suppressed = expected.GetSuppressed();
        AssertEquals(1, suppressed.Length);
        AssertEquals("fake close failure", suppressed[0].GetMessage());
        dir.Dispose();
    }

    // reported to Lucene.NET as #1409; Java resolves the links
    /// <summary>
    /// An index that is locked is locked under each of its paths
    /// </summary>
    public virtual void TestLockThroughSymbolicLink()
    {
        string root = FilterPath.Unwrap(CreateTempDir()).FullName;
        string folder = System.IO.Path.Combine(root, "index"), link = System.IO.Path.Combine(root, "link");
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            System.IO.Directory.CreateSymbolicLink(link, folder);
        }
        catch (System.IO.IOException e)
        {
            AssumeNoException("no right to make links", e);
        }

        using (Lucene.Store.Directory dir = new NIOFSDirectory(new System.IO.DirectoryInfo(folder)))
        using (Lucene.Store.Directory linked = new NIOFSDirectory(new System.IO.DirectoryInfo(link)))
        using (dir.ObtainLock("test.lock"))
        {
            LockObtainFailedException e = ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), () => linked.ObtainLock("test.lock"));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("Lock held by this virtual machine"));
        }

        System.IO.Directory.Delete(link);
    }
}
