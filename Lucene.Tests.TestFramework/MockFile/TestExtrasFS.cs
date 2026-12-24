namespace Lucene.Tests.MockFile;

public class TestExtrasFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        return Wrap(path, Random().NextBoolean(), Random().NextBoolean());
    }

    internal virtual FileSystemInfo Wrap(FileSystemInfo path, bool active, bool createDirectory)
    {
        ExtrasFS provider = new ExtrasFS(path.GetFileSystem(), active, createDirectory);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// test where extra file is created
    /// </summary>
    public virtual void TestExtraFile()
    {
        FileSystemInfo dir = Wrap(CreateTempDir(), true, false);
        Files.CreateDirectory(dir.Resolve("foobar"));
        IList<string> seen = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (FileSystemInfo path in stream)
            {
                seen.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(Arrays.AsList("extra0"), seen);
        AssertTrue(Files.IsRegularFile(dir.Resolve("foobar").Resolve("extra0")));
    }

    /// <summary>
    /// test where extra directory is created
    /// </summary>
    public virtual void TestExtraDirectory()
    {
        FileSystemInfo dir = Wrap(CreateTempDir(), true, true);
        Files.CreateDirectory(dir.Resolve("foobar"));
        IList<string> seen = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (FileSystemInfo path in stream)
            {
                seen.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(Arrays.AsList("extra0"), seen);
        AssertTrue(Files.IsDirectory(dir.Resolve("foobar").Resolve("extra0")));
    }

    /// <summary>
    /// test where no extras are created: its a no-op
    /// </summary>
    public virtual void TestNoExtras()
    {
        FileSystemInfo dir = Wrap(CreateTempDir(), false, false);
        Files.CreateDirectory(dir.Resolve("foobar"));
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (FileSystemInfo path in stream)
            {
                Fail("should not have found file: " + path);
            }
        }
    }
}
