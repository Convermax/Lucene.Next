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

namespace Org.Apache.Lucene.Tests.Mockfile;
public class TestVirusCheckingFS : MockFileSystemTestCase
{
    protected override System.IO.DirectoryInfo Wrap(System.IO.DirectoryInfo path)
    {
        VirusCheckingFS provider = new VirusCheckingFS(path.GetFileSystem(), Random().NextLong());
        return provider.WrapPath(path);
    }

    /// <summary>
    /// Test Files.delete fails if a file has an open inputstream against it
    /// </summary>
    public virtual void TestDeleteSometimesFails()
    {
        System.IO.DirectoryInfo dir = Wrap(CreateTempDir());
        int counter = 0;
        while (true)
        {
            System.IO.DirectoryInfo path = dir.Resolve("file" + counter);
            counter++;
            System.IO.Stream file = Files.NewOutputStream(path);
            file.Write(5);
            file.Dispose();
            // File is now closed, we attempt delete:
            try
            {
                Files.Delete(path);
            }
            catch (UnauthorizedAccessException ade)
            {
                // expected (sometimes)
                AssertTrue(ade.GetMessage().Contains("VirusCheckingFS is randomly refusing to delete file "));
                break;
            }

            AssertFalse(Files.Exists(path));
        }
    }
}