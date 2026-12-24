using Lucene.Util;
using StandardOpenOption = Lucene.Support.OpenOption;

namespace Lucene.Tests.MockFile;

public class TestVerboseFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        return Wrap(path, InfoStream.NO_OUTPUT);
    }

    internal virtual FileSystemInfo Wrap(FileSystemInfo path, InfoStream stream)
    {
        VerboseFS provider = new VerboseFS(path.GetFileSystem(), stream);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// InfoStream that looks for a substring and indicates if it saw it
    /// </summary>
    internal class InfoStreamListener : InfoStream
    {
        /// <summary>
        /// True if we saw the message
        /// </summary>
        internal readonly AtomicBoolean seenMessage = new AtomicBoolean(false);
        /// <summary>
        /// Expected message
        /// </summary>
        internal readonly string messageStartsWith;
        internal InfoStreamListener(string messageStartsWith)
        {
            this.messageStartsWith = messageStartsWith;
        }

        public override void Dispose()
        {
        }

        public override void Message(string component, string message)
        {
            if ("FS".Equals(component) && message.StartsWith(messageStartsWith))
            {
                seenMessage.Set(true);
            }
        }

        public override bool IsEnabled(string component)
        {
            return true;
        }

        internal virtual bool SawMessage()
        {
            return seenMessage.Get();
        }
    }

    /// <summary>
    /// Test createDirectory
    /// </summary>
    public virtual void TestCreateDirectory()
    {
        InfoStreamListener stream = new InfoStreamListener("createDirectory");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Files.CreateDirectory(dir.Resolve("subdir"));
        AssertTrue(stream.SawMessage());
        ExpectThrows<IOException>(typeof(IOException), (() => Files.CreateDirectory(dir.Resolve("subdir"))));
    }

    /// <summary>
    /// Test delete
    /// </summary>
    public virtual void TestDelete()
    {
        InfoStreamListener stream = new InfoStreamListener("delete");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Files.CreateFile(dir.Resolve("foobar"));
        Files.Delete(dir.Resolve("foobar"));
        AssertTrue(stream.SawMessage());
        ExpectThrows<IOException>(typeof(IOException), (() => Files.Delete(dir.Resolve("foobar"))));
    }

    /// <summary>
    /// Test deleteIfExists
    /// </summary>
    public virtual void TestDeleteIfExists()
    {
        InfoStreamListener stream = new InfoStreamListener("deleteIfExists");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Files.CreateFile(dir.Resolve("foobar"));
        Files.DeleteIfExists(dir.Resolve("foobar"));
        AssertTrue(stream.SawMessage());
        // no exception
        Files.DeleteIfExists(dir.Resolve("foobar"));
    }

    /// <summary>
    /// Test copy
    /// </summary>
    public virtual void TestCopy()
    {
        InfoStreamListener stream = new InfoStreamListener("copy");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Files.CreateFile(dir.Resolve("foobar"));
        Files.Copy(dir.Resolve("foobar"), dir.Resolve("baz"));
        AssertTrue(stream.SawMessage());
        ExpectThrows<IOException>(typeof(IOException), (() => Files.Copy(dir.Resolve("nonexistent"), dir.Resolve("something"))));
    }

    /// <summary>
    /// Test move
    /// </summary>
    public virtual void TestMove()
    {
        InfoStreamListener stream = new InfoStreamListener("move");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Files.CreateFile(dir.Resolve("foobar"));
        Files.Move(dir.Resolve("foobar"), dir.Resolve("baz"));
        AssertTrue(stream.SawMessage());
        ExpectThrows<IOException>(typeof(IOException), (() => Files.Move(dir.Resolve("nonexistent"), dir.Resolve("something"))));
    }

    /// <summary>
    /// Test newOutputStream
    /// </summary>
    public virtual void TestNewOutputStream()
    {
        InfoStreamListener stream = new InfoStreamListener("newOutputStream");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        Stream file = Files.NewOutputStream(dir.Resolve("output"));
        AssertTrue(stream.SawMessage());
        file.Dispose();
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewOutputStream(dir.Resolve("output"), StandardOpenOption.CREATE_NEW)));
    }

    /// <summary>
    /// Test FileChannel.open
    /// </summary>
    public virtual void TestFileChannel()
    {
        InfoStreamListener stream = new InfoStreamListener("newFileChannel");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        FileChannel channel = FileChannel.Open(dir.Resolve("foobar"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE);
        AssertTrue(stream.SawMessage());
        channel.Dispose();
        ExpectThrows<IOException>(typeof(IOException), (() => FileChannel.Open(dir.Resolve("foobar"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE)));
    }

    /// <summary>
    /// Test AsynchronousFileChannel.open
    /// </summary>
    public virtual void TestAsyncFileChannel()
    {
        InfoStreamListener stream = new InfoStreamListener("newAsynchronousFileChannel");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        ExecutorService executorService = Executors.NewFixedThreadPool(1, new NamedThreadFactory("async-io"));
        try
        {
            HashSet<StandardOpenOption> opts = Set.Of(StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE);
            AsynchronousFileChannel channel = AsynchronousFileChannel.Open(dir.Resolve("foobar"), opts, executorService);
            AssertTrue(stream.SawMessage());
            channel.Dispose();
            ExpectThrows<IOException>(typeof(IOException), (() => AsynchronousFileChannel.Open(dir.Resolve("foobar"), opts, executorService)));
            ExpectThrows<FileNotFoundException>(typeof(FileNotFoundException), (() => AsynchronousFileChannel.Open(dir.Resolve("doesNotExist.rip"))));
        }
        finally
        {
            executorService.Shutdown();
            executorService.AwaitTermination(5, TimeUnit.SECONDS);
        }
    }

    /// <summary>
    /// Test newByteChannel
    /// </summary>
    public virtual void TestByteChannel()
    {
        InfoStreamListener stream = new InfoStreamListener("newByteChannel");
        FileSystemInfo dir = Wrap(CreateTempDir(), stream);
        SeekableByteChannel channel = Files.NewByteChannel(dir.Resolve("foobar"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE);
        AssertTrue(stream.SawMessage());
        channel.Dispose();
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewByteChannel(dir.Resolve("foobar"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE)));
    }

    /// <summary>
    /// Test that verbose does not corrupt file not found exceptions
    /// </summary>
    public virtual void TestVerboseFSNoSuchFileException()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        ExpectThrows<FileNotFoundException>(typeof(FileNotFoundException), (() => FileChannel.Open(dir.Resolve("doesNotExist.rip"))));
        ExpectThrows<FileNotFoundException>(typeof(FileNotFoundException), (() => Files.NewByteChannel(dir.Resolve("stillopen"))));
    }
}
