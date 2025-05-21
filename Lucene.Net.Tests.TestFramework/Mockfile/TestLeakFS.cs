using Lucene.Util;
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

namespace Lucene.Tests.Mockfile;
public class TestLeakFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        LeakFS provider = new LeakFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test leaks via Files.newInputStream
    /// </summary>
    public virtual void TestLeakInputStream()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        System.IO.Stream leak = Files.NewInputStream(dir.Resolve("stillopen"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }

    /// <summary>
    /// Test leaks via Files.newOutputStream
    /// </summary>
    public virtual void TestLeakOutputStream()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream leak = Files.NewOutputStream(dir.Resolve("leaky"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }

    /// <summary>
    /// Test leaks via FileChannel.open
    /// </summary>
    public virtual void TestLeakFileChannel()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        FileChannel leak = FileChannel.Open(dir.Resolve("stillopen"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }

    /// <summary>
    /// Test leaks via AsynchronousFileChannel.open
    /// </summary>
    public virtual void TestLeakAsyncFileChannel()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        ExecutorService executorService = Executors.NewFixedThreadPool(1, new NamedThreadFactory("async-io"));
        try
        {
            AsynchronousFileChannel leak = AsynchronousFileChannel.Open(dir.Resolve("stillopen"), Collections.EmptySet<OpenOption>(), executorService);
            Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
            AssertTrue(e.GetMessage().Contains("file handle leaks"));
            leak.Dispose();
        }
        finally
        {
            executorService.Shutdown();
            executorService.AwaitTermination(5, TimeUnit.SECONDS);
        }
    }

    /// <summary>
    /// Test leaks via Files.newByteChannel
    /// </summary>
    public virtual void TestLeakByteChannel()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        SeekableByteChannel leak = Files.NewByteChannel(dir.Resolve("stillopen"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }
}