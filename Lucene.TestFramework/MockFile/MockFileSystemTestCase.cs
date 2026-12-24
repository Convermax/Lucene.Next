using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.MockFile;

[SuppressFileSystems("*")]
public abstract class MockFileSystemTestCase : LuceneTestCase
{
    /// <summary>
    /// wraps Path with custom behavior
    /// </summary>
    protected abstract FileSystemInfo Wrap(FileSystemInfo path);
    /// <summary>
    /// Test that Path.hashcode/equals are sane
    /// </summary>
    public virtual void TestHashCodeEquals()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        FileSystemInfo f1 = dir.Resolve("file1");
        FileSystemInfo f1Again = dir.Resolve("file1");
        FileSystemInfo f2 = dir.Resolve("file2");
        AssertEquals(f1, f1);
        AssertFalse(f1.Equals(null));
        AssertEquals(f1, f1Again);
        AssertEquals(f1.GetHashCode(), f1Again.GetHashCode());
        AssertFalse(f1.Equals(f2));
        dir.GetFileSystem().Dispose();
    }

    /// <summary>
    /// Test that URIs are not corrumpted
    /// </summary>
    public virtual void TestURI()
    {
        // plain ASCII
        ImplTestURI("file1");
    }

    public virtual void TestURIumlaute()
    {
        // Umlaute and s-zet
        ImplTestURI("äÄöÖüÜß");
    }

    public virtual void TestURIchinese()
    {
        // chinese
        ImplTestURI("中国");
    }

    private void ImplTestURI(string fileName)
    {
        AssumeFalse("broken on J9: see https://issues.apache.org/jira/browse/LUCENE-6517", Constants.JAVA_VENDOR.StartsWith("IBM", StringComparison.Ordinal));
        FileSystemInfo dir = Wrap(CreateTempDir());
        FileSystemInfo f1 = null;
        try
        {
            f1 = dir.Resolve(fileName);
        }
        catch (InvalidPathException ipe)
        {
            AssumeNoException("couldn't resolve '" + fileName + "'", ipe);
        }

        Uri uri = f1.ToUri();
        FileSystemInfo f2 = dir.GetFileSystem().Provider().GetPath(uri);
        AssertEquals(f1, f2);
        dir.GetFileSystem().Dispose();
    }

    /// <summary>
    /// Tests that newDirectoryStream with a filter works correctly
    /// </summary>
    public virtual void TestDirectoryStreamFiltered()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("file1"));
        file.Write(5);
        file.Dispose();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            int count = 0;
            foreach (FileSystemInfo path in stream)
            {
                AssertTrue(path is FilterPath);
                if (!path.GetFileName().ToString().StartsWith("extra", StringComparison.Ordinal))
                {
                    count++;
                }
            }

            AssertEquals(1, count);
        }

        dir.GetFileSystem().Dispose();
    }

    /// <summary>
    /// Tests that newDirectoryStream with globbing works correctly
    /// </summary>
    public virtual void TestDirectoryStreamGlobFiltered()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Stream file = Files.NewOutputStream(dir.Resolve("foo"));
        file.Write(5);
        file.Dispose();
        file = Files.NewOutputStream(dir.Resolve("bar"));
        file.Write(5);
        file.Dispose();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir, "f*"))
        {
            int count = 0;
            foreach (FileSystemInfo path in stream)
            {
                AssertTrue(path is FilterPath);
                ++count;
            }

            AssertEquals(1, count);
        }

        dir.GetFileSystem().Dispose();
    }
}
