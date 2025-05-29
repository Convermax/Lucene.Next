using Org.Apache.Lucene.Tests.Mockfile;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Store;
public class TestDirectory : LuceneTestCase
{
    // Test that different instances of FSDirectory can coexist on the same
    // path, can read, write, and lock files.
    public virtual void TestDirectInstantiation()
    {
        System.IO.DirectoryInfo path = CreateTempDir("testDirectInstantiation");
        byte[] largeBuffer = new byte[Random().NextInt(256 * 1024)], largeReadBuffer = new byte[largeBuffer.Length];
        for (int i = 0; i < largeBuffer.Length; i++)
        {
            // automatically loops with modulo
            largeBuffer[i] = (byte)(i);
        }

        IList<FSDirectory> dirs0 = new List();
        dirs0.Add(new NIOFSDirectory(path));
        dirs0.Add(new MMapDirectory(path));
        FSDirectory[] dirs = dirs0.ToArray<FSDirectory[]>();
        for (int i = 0; i < dirs.Length; i++)
        {
            FSDirectory dir = dirs[i];
            dir.EnsureOpen();
            string fname = "foo." + i;
            string lockname = "foo" + i + ".lck";
            Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput(fname, NewIOContext(Random()));
            @out.WriteByte((byte)(i));
            @out.WriteBytes(largeBuffer, largeBuffer.Length);
            @out.Dispose();
            foreach (FSDirectory d2 in dirs)
            {
                d2.EnsureOpen();
                AssertTrue(SlowFileExists(d2, fname));
                AssertEquals(1 + largeBuffer.Length, d2.FileLength(fname));
                IndexInput input = d2.OpenInput(fname, NewIOContext(Random()));
                AssertEquals((byte)(i), input.ReadByte());
                // read array with buffering enabled
                DummyArrays.Fill(largeReadBuffer, (byte)(0));
                input.ReadBytes(largeReadBuffer, 0, largeReadBuffer.Length, true);
                AssertArrayEquals(largeBuffer, largeReadBuffer);
                // read again without using buffer
                input.Seek(1L);
                DummyArrays.Fill(largeReadBuffer, (byte)(0));
                input.ReadBytes(largeReadBuffer, 0, largeReadBuffer.Length, false);
                AssertArrayEquals(largeBuffer, largeReadBuffer);
                input.Dispose();
            }

            // delete with a different dir
            dirs[(i + 1) % dirs.Length].DeleteFile(fname);
            foreach (FSDirectory d2 in dirs)
            {
                AssertFalse(SlowFileExists(d2, fname));
            }

            Org.Apache.Lucene.Store.Lock @lock = dir.ObtainLock(lockname);
            foreach (Org.Apache.Lucene.Store.Directory other in dirs)
            {
                ExpectThrows(typeof(LockObtainFailedException), (() => other.ObtainLock(lockname)));
            }

            @lock.Dispose();
            // now lock with different dir
            @lock = dirs[(i + 1) % dirs.Length].ObtainLock(lockname);
            @lock.Dispose();
        }

        foreach (FSDirectory dir in dirs)
        {
            dir.EnsureOpen();
            dir.Dispose();
            AssertFalse(dir.isOpen);
        }
    }

    // LUCENE-1468
    public virtual void TestNotDirectory()
    {
        System.IO.DirectoryInfo path = CreateTempDir("testnotdir");
        using (Org.Apache.Lucene.Store.Directory fsDir = new NIOFSDirectory(path))
        {
            Org.Apache.Lucene.Store.IndexOutput @out = fsDir.CreateOutput("afile", NewIOContext(Random()));
            @out.Dispose();
            AssertTrue(SlowFileExists(fsDir, "afile"));
            ExpectThrows(typeof(System.IO.IOException), (() => new NIOFSDirectory(path.Resolve("afile"))));
        }
    }

    public virtual void TestListAll()
    {
        System.IO.DirectoryInfo dir = CreateTempDir("testdir");
        AssumeFalse("this test does not expect extra files", dir.GetFileSystem().Provider() is ExtrasFS);
        System.IO.DirectoryInfo file1 = Files.CreateFile(dir.Resolve("tempfile1"));
        System.IO.DirectoryInfo file2 = Files.CreateFile(dir.Resolve("tempfile2"));
        HashSet<string> files = new HashSet(Arrays.AsList(FSDirectory.ListAll(dir)));
        AssertTrue(files.Count == 2);
        AssertTrue(files.Contains(file1.GetFileName().ToString()));
        AssertTrue(files.Contains(file2.GetFileName().ToString()));
    }
}