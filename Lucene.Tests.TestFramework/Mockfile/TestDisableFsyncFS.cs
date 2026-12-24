using J2N;
using StandardOpenOption = J2N.OpenOption;

namespace Lucene.Tests.Mockfile;

public class TestDisableFsyncFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        DisableFsyncFS provider = new DisableFsyncFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test that we don't corrumpt fsync: it just doesnt happen
    /// </summary>
    public virtual void TestFsyncWorks()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        FileChannel file = FileChannel.Open(dir.Resolve("file"), StandardOpenOption.CREATE_NEW, StandardOpenOption.READ, StandardOpenOption.WRITE);
        byte[] bytes = new byte[128];
        Random().NextBytes(bytes);
        file.Write(Special.ByteBuffer.Wrap(bytes));
        file.Force(true);
        file.Dispose();
    }
}
