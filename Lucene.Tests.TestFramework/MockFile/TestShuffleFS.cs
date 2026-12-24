namespace Lucene.Tests.MockFile;

public class TestShuffleFS : MockFileSystemTestCase
{
    protected override FileSystemInfo Wrap(FileSystemInfo path)
    {
        return Wrap(path, Random().NextInt());
    }

    internal virtual FileSystemInfo Wrap(FileSystemInfo path, int seed)
    {
        ShuffleFS provider = new ShuffleFS(path.GetFileSystem(), seed);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// test that we return directory listings correctly
    /// </summary>
    public virtual void TestShuffleWorks()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Files.CreateFile(dir.Resolve("file1"));
        Files.CreateFile(dir.Resolve("file2"));
        Files.CreateFile(dir.Resolve("file3"));
        IList<FileSystemInfo> seen = new List<FileSystemInfo>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (FileSystemInfo path in stream)
            {
                seen.Add(path);
            }
        }

        AssertEquals(3, seen.Count);
        AssertTrue(seen.Contains(dir.Resolve("file1")));
        AssertTrue(seen.Contains(dir.Resolve("file2")));
        AssertTrue(seen.Contains(dir.Resolve("file3")));
    }

    /// <summary>
    /// test that we change order of directory listings
    /// </summary>
    public virtual void TestActuallyShuffles()
    {
        FileSystemInfo dir = CreateTempDir();
        for (int i = 0; i < 100; i++)
        {
            Files.CreateFile(dir.Resolve("file" + i));
        }

        IList<string> expected = new List<string>();
        // get the raw listing from the actual filesystem
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        // shuffle until the order changes.
        for (int i = 0; i < 10000; i++)
        {
            FileSystemInfo wrapped = Wrap(dir, Random().NextInt());
            IList<string> seen = new List<string>();
            using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(wrapped))
            {
                foreach (FileSystemInfo path in stream)
                {
                    seen.Add(path.GetFileName().ToString());
                }
            }

            // we should always see the same files.
            AssertEquals(new HashSet<string>(expected), new HashSet<string>(seen));
            if (!Objects.Equals(expected, seen))
            {
                return;
            }
        }

        Fail("ordering never changed");
    }

    /// <summary>
    /// shuffle underlying contents randomly with different seeds, and ensure shuffling that again with
    /// the same seed is consistent.
    /// </summary>
    public virtual void TestConsistentOrder()
    {
        FileSystemInfo raw = CreateTempDir();
        for (int i = 0; i < 100; i++)
        {
            Files.CreateFile(raw.Resolve("file" + i));
        }

        int seed = Random().NextInt();
        FileSystemInfo dirExpected = Wrap(raw, seed);
        // get the shuffled listing for the seed.
        IList<string> expected = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dirExpected))
        {
            foreach (FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        // shuffle wrapping a different scrambled ordering each time, it should always be the same.
        for (int i = 0; i < 100; i++)
        {
            FileSystemInfo scrambled = Wrap(raw, Random().NextInt());
            FileSystemInfo ordered = Wrap(scrambled, seed);
            IList<string> seen = new List<string>();
            using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(ordered))
            {
                foreach (FileSystemInfo path in stream)
                {
                    seen.Add(path.GetFileName().ToString());
                }
            }

            // we should always see the same files in the same order
            AssertEquals(expected, seen);
        }
    }

    /// <summary>
    /// test that we give a consistent order for the same file names within different directories
    /// </summary>
    public virtual void TestFileNameOnly()
    {
        FileSystemInfo dir = Wrap(CreateTempDir());
        Files.CreateFile(dir.Resolve("file1"));
        Files.CreateFile(dir.Resolve("file2"));
        Files.CreateFile(dir.Resolve("file3"));
        IList<string> expected = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        FileSystemInfo subdir = dir.Resolve("subdir");
        Files.CreateDirectory(subdir);
        Files.CreateFile(subdir.Resolve("file3"));
        Files.CreateFile(subdir.Resolve("file2"));
        Files.CreateFile(subdir.Resolve("file1"));
        IList<string> actual = new List<string>();
        using (DirectoryStream<FileSystemInfo> stream = Files.NewDirectoryStream(subdir))
        {
            foreach (FileSystemInfo path in stream)
            {
                actual.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(expected, actual);
    }
}
