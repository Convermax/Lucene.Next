using StandardOpenOption = Lucene.Support.OpenOption;

namespace Lucene.Tests.MockFile;

public class TestDisableFsyncFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        DisableFsyncFS provider = new DisableFsyncFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test that we don't corrumpt fsync: it just doesnt happen
    /// </summary>
    public virtual void TestFsyncWorks()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        FileChannel file = FileChannel.Open(dir.Resolve("file"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE);
        byte[] bytes = new byte[128];
        Random().NextBytes(bytes);
        file.Write(ByteBuffer.Wrap(bytes));
        file.Force(true);
        file.Dispose();
    }
}
