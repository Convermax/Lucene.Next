using J2N;

namespace Lucene.Tests.Mockfile;

public class TestExtrasFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        return Wrap(path, Random().NextBoolean(), Random().NextBoolean());
    }

    internal virtual System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path, bool active, bool createDirectory)
    {
        ExtrasFS provider = new ExtrasFS(path.GetFileSystem(), active, createDirectory);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// test where extra file is created
    /// </summary>
    public virtual void TestExtraFile()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir(), true, false);
        Files.CreateDirectory(dir.Resolve("foobar"));
        IList<string> seen = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                seen.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(DummyArrays.AsList("extra0"), seen);
        AssertTrue(Files.IsRegularFile(dir.Resolve("foobar").Resolve("extra0")));
    }

    /// <summary>
    /// test where extra directory is created
    /// </summary>
    public virtual void TestExtraDirectory()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir(), true, true);
        Files.CreateDirectory(dir.Resolve("foobar"));
        IList<string> seen = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                seen.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(DummyArrays.AsList("extra0"), seen);
        AssertTrue(Files.IsDirectory(dir.Resolve("foobar").Resolve("extra0")));
    }

    /// <summary>
    /// test where no extras are created: its a no-op
    /// </summary>
    public virtual void TestNoExtras()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir(), false, false);
        Files.CreateDirectory(dir.Resolve("foobar"));
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir.Resolve("foobar")))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                Fail("should not have found file: " + path);
            }
        }
    }
}
