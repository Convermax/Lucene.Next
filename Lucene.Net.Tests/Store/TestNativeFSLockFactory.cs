using Org.Apache.Lucene.Tests.Mockfile;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
public class TestNativeFSLockFactory : BaseLockFactoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return NewFSDirectory(path, NativeFSLockFactory.INSTANCE);
    }

    /// <summary>
    /// Verify NativeFSLockFactory works correctly if the lock file exists
    /// </summary>
    public virtual void TestLockFileExists()
    {
        System.IO.DirectoryInfo tempDir = CreateTempDir();
        System.IO.DirectoryInfo lockFile = tempDir.Resolve("test.lock");
        Files.CreateFile(lockFile);
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(tempDir);
        Org.Apache.Lucene.Store.Lock l = dir.ObtainLock("test.lock");
        l.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// release the lock and test ensureValid fails
    /// </summary>
    public virtual void TestInvalidateLock()
    {
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        NativeFSLockFactory.NativeFSLock @lock = (NativeFSLockFactory.NativeFSLock)(dir.ObtainLock("test.lock"));
        @lock.EnsureValid();
        @lock.@lock.Release();
        ExpectThrows(typeof(ObjectDisposedException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir());
        NativeFSLockFactory.NativeFSLock @lock = (NativeFSLockFactory.NativeFSLock)(dir.ObtainLock("test.lock"));
        @lock.EnsureValid();
        @lock.channel.Dispose();
        ExpectThrows(typeof(ObjectDisposedException), (() =>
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
        using (Org.Apache.Lucene.Store.Directory dir = GetDirectory(CreateTempDir()))
        {
            AssumeFalse("we must be able to delete an open file", TestUtil.HasWindowsFS(dir));
            Org.Apache.Lucene.Store.Lock @lock = dir.ObtainLock("test.lock");
            @lock.EnsureValid();
            dir.DeleteFile("test.lock");
            ExpectThrows(typeof(System.IO.IOException), (() =>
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

        public override SeekableByteChannel NewByteChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            if (path.GetFileName().ToString().Equals("test.lock"))
            {
                throw new UnauthorizedAccessException(path.ToString(), null, "fake access denied");
            }

            return base.NewByteChannel(path, options, attrs);
        }
    }

    public virtual void TestBadPermissions()
    {
        // create a mock filesystem that will throw exc on creating test.lock
        System.IO.DirectoryInfo tmpDir = CreateTempDir();
        tmpDir = FilterPath.Unwrap(tmpDir).ToRealPath();
        FileSystem mock = new MockBadPermissionsFileSystem(tmpDir.GetFileSystem()).GetFileSystem(null);
        System.IO.DirectoryInfo mockPath = mock.GetPath(tmpDir.ToString());
        // we should get an IOException (typically NoSuchFileException but no guarantee) with
        // our fake AccessDenied added as suppressed.
        Org.Apache.Lucene.Store.Directory dir = GetDirectory(mockPath.Resolve("indexDir"));
        System.IO.IOException expected = ExpectThrows(typeof(System.IO.IOException), (() =>
        {
            dir.ObtainLock("test.lock");
        }));
        UnauthorizedAccessException suppressed = (UnauthorizedAccessException)(expected.GetSuppressed()[0]);
        AssertTrue(suppressed.GetMessage().Contains("fake access denied"));
        dir.Dispose();
    }
}