using Org.Apache.Lucene.Tests.Mockfile;
using Org.Apache.Lucene.Tests.Store;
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
public class TestNIOFSDirectory : BaseDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path)
    {
        return new NIOFSDirectory(path);
    }

    public virtual void TestHandleExceptionInConstructor()
    {
        System.IO.DirectoryInfo path = CreateTempDir().ToRealPath();
        LeakFS leakFS = new AnonymousLeakFS(path.GetFileSystem());
        System.IO.DirectoryInfo wrapped = leakFS.WrapPath(path);
        using (Org.Apache.Lucene.Store.Directory dir = new NIOFSDirectory(wrapped))
        {
            using (Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("test.bin", IOContext.DEFAULT))
            {
                @out.WriteString("hello");
            }

            System.IO.IOException error = ExpectThrows(typeof(System.IO.IOException), (() => dir.OpenInput("test.bin", IOContext.DEFAULT)));
            AssertEquals("simulated", error.GetMessage());
        }
    }

    private sealed class AnonymousFilterFileChannel : FilterFileChannel
    {
        public override long Size()
        {
            throw new System.IO.IOException("simulated");
        }
    }

    private sealed class AnonymousLeakFS : LeakFS
    {
        public override FileChannel NewFileChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
        {
            return new AnonymousFilterFileChannel(base.NewFileChannel(path, options, attrs));
        }
    }
}