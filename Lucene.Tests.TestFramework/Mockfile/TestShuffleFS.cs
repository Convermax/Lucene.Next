using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Mockfile;
public class TestShuffleFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        return Wrap(path, Random().NextInt());
    }

    internal virtual System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path, int seed)
    {
        ShuffleFS provider = new ShuffleFS(path.GetFileSystem(), seed);
        return provider.WrapPath(path);
    }

    /// <summary>
    /// test that we return directory listings correctly
    /// </summary>
    public virtual void TestShuffleWorks()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        Files.CreateFile(dir.Resolve("file1"));
        Files.CreateFile(dir.Resolve("file2"));
        Files.CreateFile(dir.Resolve("file3"));
        IList<System.IO.FileSystemInfo> seen = new List<System.IO.FileSystemInfo>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (System.IO.FileSystemInfo path in stream)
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
        System.IO.FileSystemInfo dir = CreateTempDir();
        for (int i = 0; i < 100; i++)
        {
            Files.CreateFile(dir.Resolve("file" + i));
        }

        IList<string> expected = new List<string>();
        // get the raw listing from the actual filesystem
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        // shuffle until the order changes.
        for (int i = 0; i < 10000; i++)
        {
            System.IO.FileSystemInfo wrapped = Wrap(dir, Random().NextInt());
            IList<string> seen = new List<string>();
            using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(wrapped))
            {
                foreach (System.IO.FileSystemInfo path in stream)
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
        System.IO.FileSystemInfo raw = CreateTempDir();
        for (int i = 0; i < 100; i++)
        {
            Files.CreateFile(raw.Resolve("file" + i));
        }

        int seed = Random().NextInt();
        System.IO.FileSystemInfo dirExpected = Wrap(raw, seed);
        // get the shuffled listing for the seed.
        IList<string> expected = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dirExpected))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        // shuffle wrapping a different scrambled ordering each time, it should always be the same.
        for (int i = 0; i < 100; i++)
        {
            System.IO.FileSystemInfo scrambled = Wrap(raw, Random().NextInt());
            System.IO.FileSystemInfo ordered = Wrap(scrambled, seed);
            IList<string> seen = new List<string>();
            using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(ordered))
            {
                foreach (System.IO.FileSystemInfo path in stream)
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
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        Files.CreateFile(dir.Resolve("file1"));
        Files.CreateFile(dir.Resolve("file2"));
        Files.CreateFile(dir.Resolve("file3"));
        IList<string> expected = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                expected.Add(path.GetFileName().ToString());
            }
        }

        System.IO.FileSystemInfo subdir = dir.Resolve("subdir");
        Files.CreateDirectory(subdir);
        Files.CreateFile(subdir.Resolve("file3"));
        Files.CreateFile(subdir.Resolve("file2"));
        Files.CreateFile(subdir.Resolve("file1"));
        IList<string> actual = new List<string>();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(subdir))
        {
            foreach (System.IO.FileSystemInfo path in stream)
            {
                actual.Add(path.GetFileName().ToString());
            }
        }

        AssertEquals(expected, actual);
    }
}