using Lucene.Util;

namespace Lucene.Tests.MockFile;

public class TestLeakFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        LeakFS provider = new LeakFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test leaks via Files.newInputStream
    /// </summary>
    public virtual void TestLeakInputStream()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        Stream leak = Files.NewInputStream(dir.Resolve("stillopen"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }

    /// <summary>
    /// Test leaks via Files.newOutputStream
    /// </summary>
    public virtual void TestLeakOutputStream()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream leak = Files.NewOutputStream(dir.Resolve("leaky"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }

    /// <summary>
    /// Test leaks via FileChannel.open
    /// </summary>
    public virtual void TestLeakFileChannel()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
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
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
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
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        SeekableByteChannel leak = Files.NewByteChannel(dir.Resolve("stillopen"));
        Exception e = ExpectThrows<Exception>(typeof(Exception), (() => dir.GetFileSystem().Dispose()));
        AssertTrue(e.GetMessage().Contains("file handle leaks"));
        leak.Dispose();
    }
}
