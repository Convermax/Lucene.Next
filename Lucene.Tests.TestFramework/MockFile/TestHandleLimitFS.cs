using Lucene.Util;

namespace Lucene.Tests.MockFile;

public class TestHandleLimitFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        return Wrap(path, 4096);
    }

    internal virtual FileSystemInfo Wrap(FileSystemInfo path, int limit)
    {
        HandleLimitFS provider = new HandleLimitFS(path.GetFileSystem(), limit);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// set a limit at n files, then open more than that and ensure we hit exception
    /// </summary>
    public virtual void TestTooManyOpenFiles()
    {
        int n = 60;
        FileSystemInfo dir = Wrap(CreateTempDir(), n);
        // create open files to exact limit
        IList<IDisposable> toClose = new List<IDisposable>();
        for (int i = 0; i < n; i++)
        {
            FileSystemInfo p = Files.CreateTempFile(dir, null, null);
            toClose.Add(Files.NewOutputStream(p));
        }

        // now exceed
        IOException e = ExpectThrows<IOException>(typeof(IOException), (() => Files.NewOutputStream(Files.CreateTempFile(dir, null, null))));
        AssertTrue(e.GetMessage().Contains("Too many open files"));
        IOUtils.Dispose(toClose);
    }
}
