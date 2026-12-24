using J2N;

namespace Lucene.Tests.Mockfile;

public class TestVirusCheckingFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        VirusCheckingFS provider = new VirusCheckingFS(path.GetFileSystem(), Random().NextLong());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test Files.delete fails if a file has an open inputstream against it
    /// </summary>
    public virtual void TestDeleteSometimesFails()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        int counter = 0;
        while (true)
        {
            System.IO.FileSystemInfo path = dir.Resolve("file" + counter);
            counter++;
            System.IO.Stream file = Files.NewOutputStream(path);
            file.Write(5);
            file.Dispose();
            // File is now closed, we attempt delete:
            try
            {
                Files.Delete(path);
            }
            catch (AccessDeniedException ade)
            {
                // expected (sometimes)
                AssertTrue(ade.GetMessage().Contains("VirusCheckingFS is randomly refusing to delete file "));
                break;
            }

            AssertFalse(Files.Exists(path));
        }
    }
}
