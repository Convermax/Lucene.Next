using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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
[SuppressFileSystems("*")]
public abstract class MockFileSystemTestCase : LuceneTestCase
{
    /// <summary>
    /// wraps Path with custom behavior
    /// </summary>
    protected abstract System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path);
    /// <summary>
    /// Test that Path.hashcode/equals are sane
    /// </summary>
    public virtual void TestHashCodeEquals()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.FileSystemInfo f1 = dir.Resolve("file1");
        System.IO.FileSystemInfo f1Again = dir.Resolve("file1");
        System.IO.FileSystemInfo f2 = dir.Resolve("file2");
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
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.FileSystemInfo f1 = null;
        try
        {
            f1 = dir.Resolve(fileName);
        }
        catch (InvalidPathException ipe)
        {
            AssumeNoException("couldn't resolve '" + fileName + "'", ipe);
        }

        Uri uri = f1.ToUri();
        System.IO.FileSystemInfo f2 = dir.GetFileSystem().Provider().GetPath(uri);
        AssertEquals(f1, f2);
        dir.GetFileSystem().Dispose();
    }

    /// <summary>
    /// Tests that newDirectoryStream with a filter works correctly
    /// </summary>
    public virtual void TestDirectoryStreamFiltered()
    {
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("file1"));
        file.Write(5);
        file.Dispose();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir))
        {
            int count = 0;
            foreach (System.IO.FileSystemInfo path in stream)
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
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir());
        System.IO.Stream file = Files.NewOutputStream(dir.Resolve("foo"));
        file.Write(5);
        file.Dispose();
        file = Files.NewOutputStream(dir.Resolve("bar"));
        file.Write(5);
        file.Dispose();
        using (DirectoryStream<System.IO.FileSystemInfo> stream = Files.NewDirectoryStream(dir, "f*"))
        {
            int count = 0;
            foreach (System.IO.FileSystemInfo path in stream)
            {
                AssertTrue(path is FilterPath);
                ++count;
            }

            AssertEquals(1, count);
        }

        dir.GetFileSystem().Dispose();
    }
}