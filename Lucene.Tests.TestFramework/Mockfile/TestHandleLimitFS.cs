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
public class TestHandleLimitFS : MockFileSystemTestCase
{
    protected override System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path)
    {
        return Wrap(path, 4096);
    }

    internal virtual System.IO.FileSystemInfo Wrap(System.IO.FileSystemInfo path, int limit)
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
        System.IO.FileSystemInfo dir = Wrap(CreateTempDir(), n);
        // create open files to exact limit
        IList<IDisposable> toClose = new List<IDisposable>();
        for (int i = 0; i < n; i++)
        {
            System.IO.FileSystemInfo p = Files.CreateTempFile(dir, null, null);
            toClose.Add(Files.NewOutputStream(p));
        }

        // now exceed
        System.IO.IOException e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() => Files.NewOutputStream(Files.CreateTempFile(dir, null, null))));
        AssertTrue(e.GetMessage().Contains("Too many open files"));
        IOUtils.Dispose(toClose);
    }
}