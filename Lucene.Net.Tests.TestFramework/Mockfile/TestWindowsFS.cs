using Lucene.Util;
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
public class TestWindowsFS : MockFileSystemTestCase
{
    public override void SetUp()
    {
        base.SetUp();
    }

    protected override System.IO.DirectoryInfo Wrap(System.IO.DirectoryInfo path)
    {
        WindowsFS provider = new WindowsFS(path.GetFileSystem());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test Files.delete fails if a file has an open inputstream against it
    /// </summary>
    public virtual void TestDeleteOpenFile()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        System.IO.Stream @is = Files.NewInputStream(dir.Resolve("stillopen"));
        System.IO.IOException e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.Delete(dir.Resolve("stillopen"))));
        AssertTrue(e.GetMessage().Contains("access denied"));
        @is.Dispose();
    }

    /// <summary>
    /// Test Files.deleteIfExists fails if a file has an open inputstream against it
    /// </summary>
    public virtual void TestDeleteIfExistsOpenFile()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        System.IO.Stream @is = Files.NewInputStream(dir.Resolve("stillopen"));
        System.IO.IOException e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.DeleteIfExists(dir.Resolve("stillopen"))));
        AssertTrue(e.GetMessage().Contains("access denied"));
        @is.Dispose();
    }

    /// <summary>
    /// Test Files.rename fails if a file has an open inputstream against it
    /// </summary>
     // TODO: what does windows do here?
    public virtual void TestRenameOpenFile()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("stillopen"));
        file.Write(5);
        file.Dispose();
        System.IO.Stream @is = Files.NewInputStream(dir.Resolve("stillopen"));
        System.IO.IOException e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.Move(dir.Resolve("stillopen"), dir.Resolve("target"), StandardCopyOption.ATOMIC_MOVE)));
        AssertTrue(e.GetMessage().Contains("access denied"));
        @is.Dispose();
    }

    public virtual void TestOpenDeleteConcurrently()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        System.IO.DirectoryInfo file = dir.Resolve("thefile");
        CyclicBarrier barrier = new CyclicBarrier(2);
        AtomicBoolean stopped = new AtomicBoolean(false);
        ThreadWrapper t = new AnonymousThreadWrapper(barrier, stopped, file);
        t.Start();
        barrier.Await();
        try
        {
            int iters = 10 + Random().NextInt(100);
            for (int i = 0; i < iters; i++)
            {
                bool opened = false;
                try
                {
                    using (System.IO.Stream stream = Files.NewOutputStream(file))
                    {
                        opened = true;
                        stream.Write(0); // just create
                    }
                }
                catch (FileNotFoundException _)
                {
                    AssertEquals("File handle leaked - file is closed but still registered", 0, ((WindowsFS)(dir.GetFileSystem().Provider())).openFiles.Count);
                    AssertFalse("caught FNF on close", opened);
                }
                catch (System.IO.FileNotFoundException _)
                {
                    AssertEquals("File handle leaked - file is closed but still registered", 0, ((WindowsFS)(dir.GetFileSystem().Provider())).openFiles.Count);
                    AssertFalse("caught FNF on close", opened);
                }

                AssertEquals("File handle leaked - file is closed but still registered", 0, ((WindowsFS)(dir.GetFileSystem().Provider())).openFiles.Count);
                Files.DeleteIfExists(file);
            }
        }
        finally
        {
            stopped.Set(true);
            t.Join();
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                barrier.Await();
            }
            catch (Exception ex)
            {
                throw new Exception(ex);
            }

            while (stopped.Get() == false)
            {
                try
                {
                    if (Random().NextBoolean())
                    {
                        Files.Delete(file);
                    }
                    else if (Random().NextBoolean())
                    {
                        Files.DeleteIfExists(file);
                    }
                    else
                    {
                        System.IO.DirectoryInfo target = file.ResolveSibling("other");
                        Files.Move(file, target);
                        Files.Delete(target);
                    }
                }
                catch (System.IO.IOException _)
                {
                }
            }
        }

        private readonly CyclicBarrier barrier;
        private readonly AtomicBoolean stopped;
        private readonly System.IO.DirectoryInfo file;
        public AnonymousThreadWrapper(CyclicBarrier barrier, AtomicBoolean stopped, System.IO.DirectoryInfo file)
        {
            this.barrier = barrier;
            this.stopped = stopped;
            this.file = file;
        }
    }

    public virtual void TestMove()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("file"));
        file.Write(1);
        file.Dispose();
        Files.Move(dir.Resolve("file"), dir.Resolve("target"));
        AssertTrue(Files.Exists(dir.Resolve("target")));
        AssertFalse(Files.Exists(dir.Resolve("file")));
        using (System.IO.Stream stream = Files.NewInputStream(dir.Resolve("target")))
        {
            AssertEquals(1, stream.Read());
        }

        file = Files.NewOutputStream(dir.Resolve("otherFile"));
        file.Write(2);
        file.Dispose();
        Files.Move(dir.Resolve("otherFile"), dir.Resolve("target"), StandardCopyOption.REPLACE_EXISTING);
        AssertTrue(Files.Exists(dir.Resolve("target")));
        AssertFalse(Files.Exists(dir.Resolve("otherFile")));
        using (System.IO.Stream stream = Files.NewInputStream(dir.Resolve("target")))
        {
            AssertEquals(2, stream.Read());
        }
    }

    public virtual void TestFileName()
    {
        Character[] reservedCharacters = WindowsPath.RESERVED_CHARACTERS.Stream().Filter(Predicate.Not(Character.ValueOf('\\').Equals())).Sorted().ToArray<Character[]>();
        string[] reservedNames = WindowsPath.RESERVED_NAMES.Stream().Sorted().ToArray<String[]>();
        string fileName;
        Random r = Random();
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        if (r.NextBoolean())
        {
            // We need at least one char after the special char
            // For example, in case of '/' we interpret `foo/` to just be a file `foo` which is valid
            // We need at least 2 chars before the special character, because resolving a drive
            // letter (C:) or a path starting with "/" will not fail on real Windows.
            fileName = RandomStrings.RandomAsciiLettersOfLength(r, r.NextInt(2, 10)) + reservedCharacters[r.NextInt(reservedCharacters.Length)] + RandomStrings.RandomAsciiLettersOfLength(r, r.NextInt(1, 10));
        }
        else
        {
            fileName = reservedNames[r.NextInt(reservedNames.Length)];
        }

        ExpectThrows(typeof(InvalidPathException), fileName, (() => dir.Resolve(fileName)));
        // some other basic tests
        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo:bar")));
        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo:bar:tar")));
        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo?bar")));
        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo<bar")));
        if (!Constants.WINDOWS)
        {
            // we need to exclude that test on Windows, because the backslash is resolved before our code
            // checks the filename:
            ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo\\bar")));
        }

        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo*bar|tar")));
        ExpectThrows(typeof(InvalidPathException), (() => dir.Resolve("foo|bar?tar")));
    }
}