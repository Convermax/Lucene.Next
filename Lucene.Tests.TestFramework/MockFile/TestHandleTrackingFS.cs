namespace Lucene.Tests.MockFile;

public class TestHandleTrackingFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        LeakFS provider = new LeakFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test that the delegate gets closed on exception in HandleTrackingFS#onClose
    /// </summary>
    public virtual void TestOnCloseThrowsException()
    {
        FileSystemInfo path = Wrap(CreateTempDir()); // we are using LeakFS under the hood if we don't get closed the test
        // fails
        HandleTrackingFS provider = new AnonymousHandleTrackingFS("test://", path.GetFileSystem());
        FileSystemInfo dir = provider.WrapPath(path);
        Stream file = Files.NewOutputStream(dir.Resolve("somefile"));
        file.Write(5);
        ExpectThrows<IOException>(typeof(IOException), file.Dispose);
        SeekableByteChannel channel = Files.NewByteChannel(dir.Resolve("somefile"));
        ExpectThrows<IOException>(typeof(IOException), channel.Dispose);
        Stream stream = Files.NewInputStream(dir.Resolve("somefile"));
        ExpectThrows<IOException>(typeof(IOException), stream.Dispose);
        DirectoryStream<FileSystemInfo> dirStream = Files.NewDirectoryStream(dir);
        ExpectThrows<IOException>(typeof(IOException), dirStream.Dispose);
    }

    private sealed class AnonymousHandleTrackingFS : HandleTrackingFS
    {
        public AnonymousHandleTrackingFS(string scheme, FileSystem @delegate) : base(scheme, @delegate)
        {
        }

        protected override void OnClose(FileSystemInfo path, object stream)
        {
            throw new IOException("boom");
        }

        protected override void OnOpen(FileSystemInfo path, object stream)
        {
        }
    }

    /// <summary>
    /// Test that the delegate gets closed on exception in HandleTrackingFS#onOpen
    /// </summary>
    public virtual void TestOnOpenThrowsException()
    {
        FileSystemInfo path = Wrap(CreateTempDir()); // we are using LeakFS under the hood if we don't get closed the test
        // fails
        HandleTrackingFS provider = new AnonymousHandleTrackingFS1("test://", path.GetFileSystem());
        FileSystemInfo dir = provider.WrapPath(path);
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewOutputStream(dir.Resolve("somefile"))));
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewByteChannel(dir.Resolve("somefile"))));
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewInputStream(dir.Resolve("somefile"))));
        ExpectThrows<IOException>(typeof(IOException), (() => Files.NewDirectoryStream(dir)));
    }

    private sealed class AnonymousHandleTrackingFS1 : HandleTrackingFS
    {
        public AnonymousHandleTrackingFS1(string scheme, FileSystem @delegate) : base(scheme, @delegate)
        {
        }

        protected override void OnClose(FileSystemInfo path, object stream)
        {
        }

        protected override void OnOpen(FileSystemInfo path, object stream)
        {
            throw new IOException("boom");
        }
    }
}
